using System.Text;
using KOTU.Core.Integration;

namespace KOTU.Core.Content;

public sealed record TextDraftInfo(Guid Id, Guid Revision, string Name, DateTime SavedUtc, int Length);

/// <summary>문서 워커 전용. 소유한 초안은 창을 넘어서 프로세스가 끝날 때까지도 다른 편집기에서 열 수 없다.</summary>
public sealed class TextDraft : IDisposable
{
    public const int MaxChars = 1024 * 1024;
    private const int MaxBytes = 4 * 1024 * 1024;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private readonly string _directory;
    private readonly Guid _id;
    private FileStream? _lease;
    private string Target => Path.Combine(_directory, $"{_id:N}.draft");

    private static string Folder()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(root)) throw new IOException("Local storage is unavailable.");
        return Path.Combine(root, DistributionPolicy.ProductId, "TextDrafts");
    }

    private TextDraft(string directory, Guid id)
    {
        if (DistributionPolicy.IsStandalone) throw new InvalidOperationException("Drafts are disabled.");
        _directory = directory;
        _id = id;
        // 강제 종료 때도 OS가 잠금을 회수한다. 본문 파일은 원자 교체하므로 잠금과 분리한다.
        _lease = new FileStream(Path.Combine(directory, $"{id:N}.lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
    }

    public static TextDraft Create() => Create(Folder());

    internal static TextDraft Create(string directory)
    {
        if (DistributionPolicy.IsStandalone) throw new InvalidOperationException("Drafts are disabled.");
        Directory.CreateDirectory(directory);
        return new TextDraft(directory, Guid.NewGuid());
    }

    public void Write(string name, string text)
    {
        if (_lease is null) throw new ObjectDisposedException(nameof(TextDraft));
        if (text.Length > MaxChars || name.Length is 0 or > 1024) throw new InvalidDataException();
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Utf8, leaveOpen: true))
        {
            writer.Write("KOTU-TextDraft-1");
            writer.Write(_id.ToByteArray());
            writer.Write(Guid.NewGuid().ToByteArray());
            writer.Write(DateTime.UtcNow.Ticks);
            writer.Write(name);
            writer.Write(text);
        }
        var data = CurrentUserProtection.Protect(stream.ToArray());
        if (data is null || data.Length > MaxBytes) throw new IOException("Draft protection failed.");
        var temporary = Target + ".tmp";
        // 같은 초안의 이전 프로세스가 교체 전에 종료된 경우에도 기존 완료본을 먼저 지우지 않는다.
        File.Delete(temporary);
        using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            file.Write(data);
            file.Flush(flushToDisk: true);
        }
        File.Move(temporary, Target, overwrite: true);
    }

    private (TextDraftInfo Info, string Text) Read()
    {
        using var file = File.OpenRead(Target);
        if (file.Length is <= 0 or > MaxBytes) throw new InvalidDataException();
        var bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        var plain = CurrentUserProtection.Unprotect(bytes) ?? throw new InvalidDataException();
        using var stream = new MemoryStream(plain);
        using var reader = new BinaryReader(stream, Utf8);
        if (reader.ReadString() != "KOTU-TextDraft-1" || new Guid(reader.ReadBytes(16)) != _id)
            throw new InvalidDataException();
        var revision = new Guid(reader.ReadBytes(16));
        var time = new DateTime(reader.ReadInt64(), DateTimeKind.Utc);
        var name = reader.ReadString();
        var text = reader.ReadString();
        if (name.Length is 0 or > 1024 || text.Length > MaxChars || stream.Position != stream.Length)
            throw new InvalidDataException();
        return (new(_id, revision, name, time, text.Length), text);
    }

    public static bool HasAvailable() => !DistributionPolicy.IsStandalone && ListAvailable(Folder(), 1).Count > 0;

    public static IReadOnlyList<TextDraftInfo> ListAvailable() => ListAvailable(Folder());

    internal static IReadOnlyList<TextDraftInfo> ListAvailable(string directory, int limit = 32)
    {
        if (DistributionPolicy.IsStandalone || !Directory.Exists(directory)) return [];
        var drafts = new List<TextDraftInfo>();
        foreach (var file in Directory.EnumerateFiles(directory, "*.draft"))
        {
            if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out var id)) continue;
            try
            {
                using var draft = new TextDraft(directory, id);
                drafts.Add(draft.Read().Info);
                if (drafts.Count == limit) break;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
                or ArgumentException or FormatException) { /* 사용 중이거나 읽을 수 없는 복구본은 보존한다. */ }
        }
        return drafts.OrderByDescending(entry => entry.SavedUtc).ToArray();
    }

    public static (TextDraft Draft, string Text) Open(TextDraftInfo entry) => Open(Folder(), entry);

    internal static (TextDraft Draft, string Text) Open(string directory, TextDraftInfo entry)
    {
        var draft = new TextDraft(directory, entry.Id);
        try
        {
            var (info, text) = draft.Read();
            if (info != entry) throw new IOException("The draft changed in another window.");
            return (draft, text);
        }
        catch
        {
            draft.Dispose();
            throw;
        }
    }

    public void Discard()
    {
        if (_lease is null) throw new ObjectDisposedException(nameof(TextDraft));
        File.Delete(Target + ".tmp");
        File.Delete(Target);
        Dispose();
    }

    public void Dispose()
    {
        _lease?.Dispose();
        _lease = null;
    }
}
