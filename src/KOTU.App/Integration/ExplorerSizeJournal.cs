using System.Buffers.Binary;
using System.Runtime.InteropServices;
using KOTU.Core.Routing;
using Microsoft.Win32.SafeHandles;

namespace KOTU.App.Integration;

/// <summary>한 탐색기의 직렬 워커에서만 쓴다. 기존 NTFS 저널을 읽기만 하고 변경하거나 생성하지 않는다.</summary>
internal sealed class ExplorerSizeJournal : IExplorerSizePlatform
{
    private const uint BackupSemantics = 0x02000000, OpenReparsePoint = 0x00200000, OpenNoRecall = 0x00100000;
    private const uint OpenExisting = 3, ShareAll = 7;
    private const uint QueryUsnJournal = 0x900f4, ReadUnprivilegedUsnJournal = 0x903ab;
    private const int MaxRange = 16 * 1024 * 1024;
    private readonly record struct Change(long Usn, ExplorerSizeChange Entry);
    private readonly List<Change> _records = [];
    private ulong _journalId;
    private char _drive;
    private long _from, _until;

    public ExplorerSizeIdentity? Identify(string path, bool directory)
    {
        // 하위 폴더는 실제 목록 권한까지 검사한다. 파일은 데이터 읽기 권한 없이 속성만 조회한다.
        using var handle = CreateFileW(path, directory ? 1u : 0u, ShareAll, 0, OpenExisting,
            BackupSemantics | OpenReparsePoint | OpenNoRecall, 0);
        if (handle.IsInvalid) return null;
        var data = new byte[52]; // BY_HANDLE_FILE_INFORMATION
        if (!GetFileInformationByHandle(handle, data)) return null;
        var attributes = (FileAttributes)BitConverter.ToUInt32(data);
        if ((attributes & FileAttributes.Directory) != (directory ? FileAttributes.Directory : 0) ||
            (attributes & FileAttributes.ReparsePoint) != 0 || ExplorerListing.IsCloudPlaceholder(attributes))
            return null;
        var id = ((ulong)BitConverter.ToUInt32(data, 44) << 32) | BitConverter.ToUInt32(data, 48);
        var length = ((long)BitConverter.ToUInt32(data, 32) << 32) | BitConverter.ToUInt32(data, 36);
        return id == 0 ? null : new ExplorerSizeIdentity(BitConverter.ToUInt32(data, 28), id, length,
            !directory && BitConverter.ToUInt32(data, 40) > 1);
    }

    private static SafeFileHandle OpenVolume(string root) =>
        CreateFileW(@"\\.\" + root[..2], 0x20 /* FILE_TRAVERSE */, ShareAll, 0, OpenExisting, BackupSemantics, 0);

    public ExplorerSizeCursor? Query(string root)
    {
        if (root.Length < 3 || !char.IsAsciiLetter(root[0]) || root[1] != ':' ||
            new DriveInfo(root[..3]).DriveFormat != "NTFS" ||
            Identify(root, true) is not { } target || Identify(root[..3], true)?.Volume != target.Volume)
            return null;
        using var volume = OpenVolume(root);
        var state = new byte[128];
        if (volume.IsInvalid ||
            !DeviceIoControl(volume, QueryUsnJournal, null, 0, state, state.Length, out int count, 0) || count < 32)
            return null;
        var first = Math.Max(BitConverter.ToInt64(state, 8), BitConverter.ToInt64(state, 24));
        return new ExplorerSizeCursor(BitConverter.ToUInt64(state), BitConverter.ToInt64(state, 16), first);
    }

    public IReadOnlyList<ExplorerSizeChange>? ReadChanges(string root, ExplorerSizeCursor previous, ExplorerSizeCursor current,
        CancellationToken cancellation)
    {
        // 인접 행의 저장 시각이 조금씩 다르다. 같은 범위의 기록은 한 번만 읽고 각 시작점에서 자른다.
        var start = previous.Next;
        if (previous.JournalId != current.JournalId || start < current.First || start > current.Next ||
            current.Next - start > MaxRange) return null;
        if (_journalId != current.JournalId || _drive != root[0] || start > _until ||
            current.Next < _until || current.Next - _from > MaxRange)
        {
            _records.Clear();
            _drive = root[0];
            _journalId = current.JournalId;
            _from = _until = start;
        }
        if (start < _from || _until < current.Next)
        {
            using var volume = OpenVolume(root);
            if (volume.IsInvalid) return null;
            int restore = _records.Count;
            bool committed = false;
            try
            {
                if (!Collect(volume, start, _from, cancellation) ||
                    !Collect(volume, _until, current.Next, cancellation)) return null;
                _from = Math.Min(start, _from);
                _until = current.Next;
                committed = true;
            }
            finally
            {
                if (!committed) _records.RemoveRange(restore, _records.Count - restore);
            }
        }
        var affected = new List<ExplorerSizeChange>();
        foreach (var change in _records)
        {
            cancellation.ThrowIfCancellationRequested();
            if (change.Usn < start) continue;
            affected.Add(change.Entry);
        }
        return affected;
    }

    private bool Collect(SafeFileHandle volume, long from, long stop, CancellationToken cancellation)
    {
        if (from >= stop) return true;
        var request = new byte[48]; // READ_USN_JOURNAL_DATA_V1, 대기 없이 V2만 요청한다.
        BinaryPrimitives.WriteUInt32LittleEndian(request.AsSpan(8), uint.MaxValue);
        BinaryPrimitives.WriteUInt64LittleEndian(request.AsSpan(32), _journalId);
        request[40] = request[42] = 2;
        var buffer = new byte[65536];
        while (from < stop)
        {
            cancellation.ThrowIfCancellationRequested();
            BinaryPrimitives.WriteInt64LittleEndian(request, from);
            if (!DeviceIoControl(volume, ReadUnprivilegedUsnJournal, request, request.Length,
                    buffer, buffer.Length, out int used, 0) || used < 8 || used > buffer.Length) return false;
            var next = BitConverter.ToInt64(buffer);
            if (next <= from) return false;
            for (var pos = 8; pos < used;)
            {
                if (used - pos < 60) return false;
                int size = BitConverter.ToInt32(buffer, pos);
                if (size < 60 || size > used - pos || BitConverter.ToUInt16(buffer, pos + 4) != 2) return false;
                long usn = BitConverter.ToInt64(buffer, pos + 24);
                if (usn < from || usn >= next) return false;
                // 비관리자 기록은 이름이 없을 수 있다. ID 쌍과 원인을 보존해 이동 양쪽과 쓰기를 구분한다.
                if (usn < stop)
                {
                    const uint data = 0x7, basicInfo = 0x8000, close = 0x80000000;
                    uint reason = BitConverter.ToUInt32(buffer, pos + 40);
                    bool dataOnly = (reason & data) != 0 && (reason & ~(data | basicInfo | close)) == 0;
                    _records.Add(new(usn, new(BitConverter.ToUInt64(buffer, pos + 8),
                        BitConverter.ToUInt64(buffer, pos + 16), dataOnly)));
                }
                pos += size;
            }
            from = next;
        }
        return true;
    }

    public byte[]? Protect(byte[] data) => Transform(data, true);
    public byte[]? Unprotect(byte[] data) => Transform(data, false);

    // DPAPI의 현재 사용자 범위와 무결성 검사를 이용한다. 실패 시 평문 사본은 남기지 않는다.
    private static byte[]? Transform(byte[] data, bool protect)
    {
        var pinned = GCHandle.Alloc(data, GCHandleType.Pinned);
        Blob output = default;
        try
        {
            var input = new Blob { Size = data.Length, Data = pinned.AddrOfPinnedObject() };
            const int UIForbidden = 1;
            bool ok = protect
                ? CryptProtectData(ref input, 0, 0, 0, 0, UIForbidden, out output)
                : CryptUnprotectData(ref input, 0, 0, 0, 0, UIForbidden, out output);
            if (!ok || output.Size <= 0 || output.Data == 0) return null;
            var result = new byte[output.Size];
            Marshal.Copy(output.Data, result, 0, output.Size);
            return result;
        }
        finally
        {
            if (output.Data != 0) LocalFree(output.Data);
            pinned.Free();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Blob { public int Size; public nint Data; }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, uint share, nint security,
        uint disposition, uint flags, nint template);
    [DllImport("kernel32.dll")]
    private static extern bool GetFileInformationByHandle(SafeFileHandle file, [Out] byte[] info);
    [DllImport("kernel32.dll")]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[]? input, int inputLength,
        [Out] byte[] output, int capacity, out int written, nint overlapped);
    [DllImport("crypt32.dll")]
    private static extern bool CryptProtectData(ref Blob input, nint description, nint entropy, nint reserved,
        nint prompt, int flags, out Blob output);
    [DllImport("crypt32.dll")]
    private static extern bool CryptUnprotectData(ref Blob input, nint description, nint entropy, nint reserved,
        nint prompt, int flags, out Blob output);
    [DllImport("kernel32.dll")]
    private static extern nint LocalFree(nint handle);
}
