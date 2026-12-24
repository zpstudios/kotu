using System.Text;

namespace KOTU.Core.Routing;

public static class ExplorerComparison
{
    public abstract record Result;
    public sealed record Images<T>(T Left, T Right) : Result;
    public sealed record Text(IReadOnlyList<Row> Rows, string LeftEncoding, string RightEncoding) : Result;
    public enum Change { Same, Added, Removed, Changed }
    public sealed record Row(int? LeftLine, string? Left, int? RightLine, string? Right, Change Kind);

    public static bool IsPair(IReadOnlyList<ExplorerListing.Entry> files) =>
        files is [{ IsFolder: false }, { IsFolder: false }] &&
        !ExplorerMenuTarget.SamePath(files[0].Path, files[1].Path);

    private static bool? IsImage(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" or ".png" or ".gif" or ".bmp" or ".tif" or ".tiff" or ".webp" or ".apng" => true,
        ".txt" or ".md" or ".markdown" or ".ini" or ".log" or ".htm" or ".html" or ".csv" or ".tsv"
            or ".xml" or ".json" or ".css" or ".js" or ".cs" or ".py" or ".yaml" or ".yml" => false,
        _ => null,
    };

    // Decode sequentially on a worker. Check both before opening either, again just before
    // each read and after processing. These are metadata checks, not atomic file snapshots.
    public static Task<Result> CompareAsync<T>(IReadOnlyList<ExplorerListing.Entry> files,
        Func<byte[], CancellationToken, Task<T>> decode, CancellationToken token) => Task.Run<Result>(async () =>
    {
        if (!IsPair(files) || IsImage(files[0].Path) is not bool images || IsImage(files[1].Path) != images)
            throw new InvalidDataException("Choose two supported images or two text files.");
        var limit = images ? 32 : 1;
        foreach (var file in files)
        {
            if (file.Size < 0 || file.Size > limit * 1024 * 1024)
                throw new InvalidDataException($"Comparison is limited to {limit} MiB per file for this format.");
            Check(file);
        }
        Result result;
        if (images)
        {
            var left = await decode(await ReadAsync(files[0]), token);
            var right = await decode(await ReadAsync(files[1]), token);
            result = new Images<T>(left, right);
        }
        else result = CompareText(await ReadAsync(files[0]), await ReadAsync(files[1]), token);
        foreach (var file in files) Check(file);
        token.ThrowIfCancellationRequested();
        return result;

        void Check(ExplorerListing.Entry file)
        {
            token.ThrowIfCancellationRequested();
            if ((OperatingSystem.IsWindows() && !ExplorerMenuValidation.IsSafeAbsolutePath(file.Path)) ||
                !ExplorerFileSearch.CanUse(file) ||
                ExplorerFileIdentity.ReadLocal(file.Path, file.IsPlaceholder, token)?.Matches(file) != true)
                throw new IOException("The file changed or is unavailable.");
        }
        async Task<byte[]> ReadAsync(ExplorerListing.Entry file)
        {
            Check(file);
            using var stream = new FileStream(file.Path, FileMode.Open, FileAccess.Read, FileShare.Read,
                65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
            if (stream.Length != file.Size) throw new IOException("The file size changed.");
            var data = new byte[(int)file.Size];
            await stream.ReadExactlyAsync(data, token);
            return data;
        }
    }, token);

    private static (string[] Lines, string Encoding) Decode(byte[] bytes)
    {
        Encoding[] formats = [new UTF32Encoding(false, true, true), new UTF32Encoding(true, true, true),
            new UnicodeEncoding(false, true, true), new UnicodeEncoding(true, true, true), new UTF8Encoding(true, true)];
        var bom = formats.FirstOrDefault(f => bytes.AsSpan().StartsWith(f.Preamble));
        var encoding = bom ?? formats[^1];
        string text;
        try { text = encoding.GetString(bytes.AsSpan(bom?.GetPreamble().Length ?? 0)); }
        catch (DecoderFallbackException) when (bom == null)
        {
            encoding = CodePagesEncodingProvider.Instance.GetEncoding(949,
                EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)
                ?? throw new InvalidDataException("CP949 is unavailable.");
            text = encoding.GetString(bytes);
        }
        if (text.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t' or '\f')))
            throw new InvalidDataException("This file contains binary data.");
        // Preserve a trailing blank line. Bound allocations even for a file consisting only of newlines.
        var lines = text.Length == 0 ? Array.Empty<string>() :
            text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n', 10_001);
        if (lines.Length > 10_000 || lines.Any(l => l.Length > 4096))
            throw new InvalidDataException("Text comparison supports 10,000 lines and 4,096 characters per line.");
        return (lines, encoding.CodePage == 949 ? "CP949" : encoding.WebName.ToUpperInvariant());
    }

    internal static Text CompareText(byte[] first, byte[] second, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var (left, leftEncoding) = Decode(first);
        var (right, rightEncoding) = Decode(second);
        int prefix = 0, m = left.Length, n = right.Length;
        while (prefix < Math.Min(m, n) && left[prefix] == right[prefix]) prefix++;
        while (m > prefix && n > prefix && left[m - 1] == right[n - 1]) { m--; n--; }
        // Longest common subsequence on the unmatched middle. Integer IDs bound the cost of
        // each comparison even for long lines with similar prefixes. Table fits in 8 MiB.
        int height = m - prefix + 1, width = n - prefix + 1;
        if ((long)height * width > 4_000_000)
            throw new InvalidDataException("Too many unmatched lines. Compare smaller sections of these files.");
        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        int Id(string line) => ids.TryGetValue(line, out var id) ? id : ids[line] = ids.Count;
        var a = left.Select(Id).ToArray();
        var b = right.Select(Id).ToArray();
        var table = new ushort[height * width];
        int Index(int x, int y) => (x - prefix) * width + y - prefix;
        for (var x = m - 1; x >= prefix; x--)
        {
            token.ThrowIfCancellationRequested();
            for (var y = n - 1; y >= prefix; y--)
            {
                var k = Index(x, y);
                table[k] = a[x] == b[y] ? (ushort)(1 + table[k + width + 1])
                    : Math.Max(table[k + width], table[k + 1]);
            }
        }
        var rows = new List<Row>();
        int i = 0, j = 0;
        void Same() => rows.Add(new(i + 1, left[i++], j + 1, right[j++], Change.Same));
        while (i < prefix) Same();
        while (i < m || j < n)
        {
            token.ThrowIfCancellationRequested();
            if (i < m && j < n && a[i] == b[j]) { Same(); continue; }
            int from = i, to = j;
            while (i < m && j < n && a[i] != b[j])
            {
                if (table[Index(i + 1, j)] >= table[Index(i, j + 1)]) i++;
                else j++;
            }
            if (i == m || j == n) { i = m; j = n; }
            while (from < i && to < j)
                rows.Add(new(from + 1, left[from++], to + 1, right[to++], Change.Changed));
            while (from < i) rows.Add(new(from + 1, left[from++], null, null, Change.Removed));
            while (to < j) rows.Add(new(null, null, to + 1, right[to++], Change.Added));
        }
        while (i < left.Length) Same();
        return new(rows, leftEncoding, rightEncoding);
    }
}
