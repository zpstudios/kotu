using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace KOTU.Core.Routing;

public sealed class ExplorerFileSearch
{
    public sealed record Batch(IReadOnlyList<ExplorerListing.Entry> Files, long Checked, long Skipped, bool Limited);
    public const int Limit = 10_000;
    private const int BatchSize = 64;
    private readonly string _name;
    private readonly HashSet<string> _extensions = new(StringComparer.OrdinalIgnoreCase);
    private readonly long _min, _max;
    private readonly DateOnly _from, _to;

    public ExplorerFileSearch(string name, string extensions, string minBytes, string maxBytes, string from, string to)
    {
        _name = name.Trim();
        foreach (var part in extensions.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var ext = part.StartsWith("*.", StringComparison.Ordinal) ? part[2..] : part.TrimStart('.');
            if (ext.Length == 0 || ext.IndexOfAny(['.', '*', '?', '/', '\\', ':']) >= 0)
                throw new FormatException("Use extensions such as txt, md or .pdf.");
            _extensions.Add("." + ext);
        }
        _min = Bytes(minBytes, 0);
        _max = Bytes(maxBytes, long.MaxValue);
        if (_min > _max) throw new FormatException("Minimum size exceeds maximum size.");
        _from = Day(from, DateOnly.MinValue);
        _to = Day(to, DateOnly.MaxValue);
        if (_from > _to) throw new FormatException("The start date is after the end date.");

        static long Bytes(string text, long fallback) => string.IsNullOrWhiteSpace(text) ? fallback :
            long.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value :
            throw new FormatException("Enter file sizes in whole bytes, without separators.");
        static DateOnly Day(string text, DateOnly fallback) => string.IsNullOrWhiteSpace(text) ? fallback :
            DateOnly.TryParseExact(text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ?
                day : throw new FormatException("Enter dates as yyyy-MM-dd.");
    }

    internal bool Matches(string name, long bytes, DateTime modified)
    {
        var date = DateOnly.FromDateTime(modified);
        return bytes >= _min && bytes <= _max && date >= _from && date <= _to &&
            name.Contains(_name, StringComparison.OrdinalIgnoreCase) &&
            (_extensions.Count == 0 || _extensions.Contains(Path.GetExtension(name)));
    }

    internal static bool Safe(FileAttributes attributes) => attributes != 0 &&
        (attributes & FileAttributes.ReparsePoint) == 0 && !ExplorerListing.IsCloudPlaceholder(attributes);

    // Check ancestors from the volume down before reading the selected folder or opening a result.
    // Keep the original enumeration bits: RecallOnOpen can disappear on a second attribute read.
    private static bool LocalFolder(string path)
    {
        if (path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal) ||
            !Path.IsPathFullyQualified(path)) return false;
        if (OperatingSystem.IsWindows() && (!ExplorerMenuValidation.IsSafeAbsolutePath(path) ||
            new DriveInfo(Path.GetPathRoot(path)!).DriveType is not (DriveType.Fixed or DriveType.Removable)))
            return false;
        var parents = new Stack<string>();
        for (string? current = path; current != null; current = Path.GetDirectoryName(current))
            parents.Push(current);
        while (parents.TryPop(out var folder))
        {
            var attributes = File.GetAttributes(folder);
            if (!Safe(attributes) || (attributes & FileAttributes.Directory) == 0) return false;
        }
        return true;
    }

    public static Task<bool> CanUseAsync(ExplorerListing.Entry entry) => Task.Run(() => CanUse(entry));

    internal static bool CanUse(ExplorerListing.Entry entry)
    {
        try
        {
            var folder = entry.IsFolder ? entry.Path : Path.GetDirectoryName(entry.Path);
            if (!Safe(entry.Attributes) || entry.IsPlaceholder || folder == null || !LocalFolder(folder)) return false;
            if (entry.IsFolder) return Directory.GetCreationTime(entry.Path) == entry.Created;
            var file = new FileInfo(entry.Path);
            return Safe(file.Attributes) && file.Exists && file.CreationTime == entry.Created &&
                file.Length == entry.Size && file.LastWriteTime == entry.Modified;
        }
        catch (Exception ex) when (Unavailable(ex)) { return false; }
    }

    private static bool Unavailable(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException;

    // Two batches at most wait for rendering. Consumer disposal also stops a blocked producer.
    public async IAsyncEnumerable<Batch> FindAsync(ExplorerListing.Entry root, bool includeHidden,
        [EnumeratorCancellation] CancellationToken cancellation = default)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        var token = lifetime.Token;
        var output = Channel.CreateBounded<Batch>(2);
        var worker = Task.Run(async () =>
        {
            try
            {
                token.ThrowIfCancellationRequested();
                if (!root.IsFolder || !CanUse(root))
                    throw new IOException("The local folder is no longer available.");
                await ScanAsync(root.Path, includeHidden, output.Writer, token).ConfigureAwait(false);
                output.Writer.TryComplete();
            }
            catch (Exception ex) { output.Writer.TryComplete(ex); }
        });
        try
        {
            await foreach (var batch in output.Reader.ReadAllAsync(token).ConfigureAwait(false))
            {
                token.ThrowIfCancellationRequested();
                yield return batch;
            }
        }
        finally
        {
            lifetime.Cancel();
            await worker.ConfigureAwait(false);
        }
    }

    private async Task ScanAsync(string path, bool includeHidden, ChannelWriter<Batch> output, CancellationToken token)
    {
        var folders = new Stack<string>();
        folders.Push(path);
        var timer = Stopwatch.StartNew();
        var files = new List<ExplorerListing.Entry>(BatchSize);
        long examined = 0, skipped = 0;
        var count = 0;
        while (folders.TryPop(out var folder))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                if (!LocalFolder(folder)) { skipped++; continue; }
                foreach (var item in new DirectoryInfo(folder).EnumerateFileSystemInfos())
                {
                    token.ThrowIfCancellationRequested();
                    var attributes = item.Attributes;
                    if (!ExplorerListing.ShouldShow(attributes, includeHidden)) continue;
                    if (!Safe(attributes)) skipped++;
                    else if (item is DirectoryInfo) folders.Push(item.FullName);
                    else if (item is FileInfo file)
                    {
                        examined++;
                        if (Matches(file.Name, file.Length, file.LastWriteTime))
                        {
                            if (count == Limit)
                            {
                                await FlushAsync(true).ConfigureAwait(false);
                                return;
                            }
                            files.Add(new(file.FullName, file.Name, false, file.Length, file.LastWriteTime,
                                file.CreationTime, Attributes: attributes));
                            count++;
                        }
                    }
                    if (files.Count == BatchSize || timer.ElapsedMilliseconds >= 120)
                        await FlushAsync(false).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (Unavailable(ex)) { skipped++; }
        }
        await FlushAsync(false).ConfigureAwait(false);

        async ValueTask FlushAsync(bool limited)
        {
            await output.WriteAsync(new(files.ToArray(), examined, skipped, limited), token).ConfigureAwait(false);
            files.Clear();
            timer.Restart();
        }
    }
}
