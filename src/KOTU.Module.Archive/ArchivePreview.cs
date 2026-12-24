using System.Text;

namespace KOTU.Module.Archive;

internal enum PreviewKind { Text, Image, Pdf }

internal static class ArchivePreview
{
    internal static PreviewKind? Kind(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".txt" or ".md" or ".log" or ".csv" or ".tsv" or ".json" or ".xml" or ".ini" or ".yaml" or ".yml"
            or ".html" or ".htm" or ".css" or ".cs" or ".js" or ".py" => PreviewKind.Text,
        ".jpg" or ".jpeg" or ".png" or ".gif" or ".bmp" or ".tif" or ".tiff" or ".webp" => PreviewKind.Image,
        ".pdf" => PreviewKind.Pdf,
        _ => null,
    };

    internal static int Validate(string path, long size)
    {
        var invalid = Path.GetInvalidFileNameChars();
        if (path.Replace('\\', '/').Split('/').Any(p => p.Length == 0 || p.EndsWith('.') || p.EndsWith(' ') ||
            p.IndexOfAny(invalid) >= 0))
            throw new InvalidDataException("This entry has an unsafe path.");
        var kind = Kind(path) ?? throw new InvalidDataException("Unsupported preview format.");
        int limit = kind == PreviewKind.Text ? 1 : 32;
        if (size < 0 || size > limit * 1024 * 1024)
            throw new InvalidDataException($"Preview is limited to {limit} MiB for this file type.");
        return (int)size;
    }

    // The tree strips leading separators. Match the displayed key, then validate the original name.
    internal static T Find<T>(IEnumerable<T> entries, Func<T, string?> name, string path, CancellationToken token)
    {
        T result = default!;
        bool found = false;
        foreach (var entry in entries)
        {
            token.ThrowIfCancellationRequested();
            if (name(entry) is not { } raw ||
                !ArchiveEntryTree.NormalizePath(raw).Equals(path, StringComparison.OrdinalIgnoreCase)) continue;
            if (found || raw.Replace('\\', '/') != path)
                throw new InvalidDataException("Ambiguous or unsafe entry name.");
            result = entry;
            found = true;
        }
        return found ? result : throw new InvalidDataException("The entry changed. Reopen the archive.");
    }

    internal static string DecodeText(byte[] bytes)
    {
        Encoding[] encodings =
        [
            new UTF32Encoding(false, true, true), new UTF32Encoding(true, true, true),
            new UnicodeEncoding(false, true, true), new UnicodeEncoding(true, true, true),
            new UTF8Encoding(true, true)
        ];
        var bom = encodings.FirstOrDefault(e => bytes.AsSpan().StartsWith(e.Preamble));
        string text;
        try { text = (bom ?? encodings[^1]).GetString(bytes.AsSpan(bom?.GetPreamble().Length ?? 0)); }
        catch (DecoderFallbackException) when (bom is null)
        {
            var cp949 = CodePagesEncodingProvider.Instance.GetEncoding(949,
                EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
            if (cp949 is null) throw;
            text = cp949.GetString(bytes);
        }
        if (text.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t' or '\f')))
            throw new InvalidDataException("This file contains binary data.");
        return text;
    }
}

// A fixed backing array prevents the decompressor growing an output past its declared size.
internal sealed class PreviewOutput : MemoryStream
{
    private readonly CancellationToken _token;
    private readonly byte[] _bytes;
    private int _written;

    internal PreviewOutput(int size, CancellationToken token) : this(new byte[size], token) { }

    private PreviewOutput(byte[] bytes, CancellationToken token) : base(bytes, writable: true)
    {
        _bytes = bytes;
        _token = token;
        SetLength(0);
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        _token.ThrowIfCancellationRequested();
        if (count > _bytes.Length - _written || Position != _written)
            throw new InvalidDataException("Unexpected entry length.");
        base.Write(buffer, offset, count);
        _written += count;
    }

    internal byte[] Complete()
    {
        _token.ThrowIfCancellationRequested();
        if (_written != _bytes.Length) throw new InvalidDataException("Incomplete archive entry.");
        return _bytes;
    }
}
