using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KOTU.Core.Integration;

namespace KOTU.Core.Routing;

public sealed partial class ExplorerFolderSizeService
{
    private sealed class DiskStore(IExplorerSizePlatform platform, string? cacheDirectory)
    {
        public const int EntryLimit = 131072, CharacterLimit = 4 * 1024 * 1024, FolderLimit = 16384;
        private const int FileLimit = 16 * 1024 * 1024, TotalLimit = 64 * 1024 * 1024, CountLimit = 128;
        public readonly IExplorerSizePlatform Platform = platform;
        private static readonly object WriteGate = new();

        public History? Begin(ExplorerFolderSizeService owner, string path, SizeScope? scope, bool cold, ScanCounts counts,
            CancellationToken cancellation)
        {
            try
            {
                var directory = cacheDirectory;
                if (directory is null)
                {
                    var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    if (string.IsNullOrEmpty(local) || !OperatingSystem.IsWindows() ||
                        path.StartsWith(@"\\", StringComparison.Ordinal) ||
                        new DriveInfo(Path.GetPathRoot(path)!).DriveType != DriveType.Fixed) return null;
                    directory = Path.Combine(local, "KOTU.Cache",
                        DistributionPolicy.IsStandalone ? "KOTU.Standalone" : DistributionPolicy.ProductId,
                        "FolderSizes", "v1");
                }
                // 설치 디렉터리 밖에 둔다. 자기 자신·그 조상의 합계를 계산하며 새 변경을 만들지 않는다.
                directory = Normalize(directory);
                if (Within(directory, path) || Within(path, directory) || !SafePath(directory) ||
                    Platform.Identify(path, true) is not { } identity) return null;
                var filename = CacheFile(directory, path);
                var history = new History(this, owner, path, filename, identity, counts);
                history.Prepare(scope, cold, cancellation);
                return history;
            }
            catch (Exception error) when (Recoverable(error)) { return null; }
        }

        public static string CacheFile(string directory, string path)
        {
            var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path.ToUpperInvariant())));
            return Path.Combine(directory, key + ".bin");
        }

        private static bool Recoverable(Exception error) => IsReadError(error) ||
            error is InvalidDataException or InvalidOperationException or JsonException or CryptographicException
                or System.ComponentModel.Win32Exception or DllNotFoundException or EntryPointNotFoundException;

        private static bool SafePath(string path)
        {
            for (string? current = path; current is not null; current = Path.GetDirectoryName(current))
            {
                try
                {
                    if (UnsafeAttributes(File.GetAttributes(current)) is not null) return false;
                }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
            }
            return true;
        }

        public DiskTree? Load(string filename)
        {
            try
            {
                if (!File.Exists(filename) || !SafePath(filename)) return null;
                using var stream = new FileStream(filename, FileMode.Open, FileAccess.Read,
                    FileShare.Read | FileShare.Delete);
                if (stream.Length is <= 0 or > FileLimit) return null;
                var bytes = new byte[(int)stream.Length];
                stream.ReadExactly(bytes);
                if (Platform.Unprotect(bytes) is not { Length: > 0 and <= FileLimit } data) return null;
                return JsonSerializer.Deserialize<DiskTree>(data);
            }
            catch (Exception error) when (Recoverable(error)) { return null; }
        }

        public bool Save(string filename, DiskTree tree, CancellationToken cancellation, Func<bool>? ready = null)
        {
            string? temporary = null;
            try
            {
                cancellation.ThrowIfCancellationRequested();
                var data = JsonSerializer.SerializeToUtf8Bytes(tree);
                if (data.Length > FileLimit || Platform.Protect(data) is not { Length: > 0 and <= FileLimit } bytes)
                    return false;
                var directory = Path.GetDirectoryName(filename)!;
                lock (WriteGate)
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (!SafePath(filename)) return false;
                    Directory.CreateDirectory(directory);
                    var target = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
                    using (var file = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        temporary = target;
                        file.Write(bytes);
                    }
                    cancellation.ThrowIfCancellationRequested();
                    if (ready?.Invoke() == false) return false;
                    File.Move(temporary, filename, overwrite: true);
                    temporary = null;
                    Trim(directory);
                    return true;
                }
            }
            catch (Exception error) when (Recoverable(error)) { return false; }
            finally
            {
                if (temporary is not null) DeleteCacheFile(temporary);
            }
        }

        private static void Trim(string directory)
        {
            long total = 0;
            int count = 0;
            foreach (var file in new DirectoryInfo(directory).EnumerateFiles()
                         .OrderByDescending(entry => entry.LastWriteTimeUtc))
            {
                if (UnsafeAttributes(file.Attributes) is not null) continue;
                if (file.Extension == ".bin" && file.Name.Length == 68 && file.Name[..64].All(char.IsAsciiHexDigit))
                {
                    total += file.Length;
                    if (++count > CountLimit || total > TotalLimit) DeleteCacheFile(file.FullName);
                }
                else if (file.Extension == ".tmp" && file.Name.Length == 36 &&
                    Guid.TryParseExact(file.Name[..32], "N", out _) && file.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-1))
                    DeleteCacheFile(file.FullName);
            }
        }

        private static void DeleteCacheFile(string path)
        {
            try { File.Delete(path); }
            catch (Exception error) when (IsReadError(error)) { }
        }
    }
}
