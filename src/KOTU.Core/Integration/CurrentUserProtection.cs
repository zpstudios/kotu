using System.Runtime.InteropServices;

namespace KOTU.Core.Integration;

public static class CurrentUserProtection
{
    public static byte[]? Protect(byte[] data) => Transform(data, true);
    public static byte[]? Unprotect(byte[] data) => Transform(data, false);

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

    [DllImport("crypt32.dll")]
    private static extern bool CryptProtectData(ref Blob input, nint description, nint entropy, nint reserved,
        nint prompt, int flags, out Blob output);
    [DllImport("crypt32.dll")]
    private static extern bool CryptUnprotectData(ref Blob input, nint description, nint entropy, nint reserved,
        nint prompt, int flags, out Blob output);
    [DllImport("kernel32.dll")]
    private static extern nint LocalFree(nint handle);
}
