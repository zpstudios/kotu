using System.IO.Compression;
using KOTU.Module.Archive;
using Xunit;

namespace KOTU.Module.Archive.Tests;

public class ArchiveDetailsTests
{
    [Fact]
    public void Zip_ratio_reuses_central_directory_and_allows_over_100_percent()
    {
        var path = Path.Combine(Path.GetTempPath(), "kotu-details-" + Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            using (var output = zip.CreateEntry("one.txt", CompressionLevel.NoCompression).Open())
                output.WriteByte((byte)'a');
            var expected = (int)(100 * new FileInfo(path).Length);
            Assert.True(expected > 100);
            Assert.Equal(expected, ArchiveQuickInfo.TryGetZipCompressionPercent(path));
            var rows = ArchiveQuickInfo.BuildRows(path);
            Assert.Contains(rows, row => row.Label == "Compression" && row.Value == expected + "%");
            Assert.Equal(new[] { "File", "Size", "Modified" }, rows.Take(3).Select(r => r.Label));
            var selected = ArchiveQuickInfo.BuildRows(path, recheck: () => true);
            Assert.Equal(rows.Skip(3).Select(r => (r.Label, r.Value)), selected.Select(r => (r.Label, r.Value)));
            Assert.Empty(ArchiveQuickInfo.BuildRows(path, recheck: () => false));
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            Assert.Throws<OperationCanceledException>(() => ArchiveQuickInfo.TryGetZipCompressionPercent(path, cancellation.Token));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Empty_zip_and_other_archive_formats_are_omitted_without_backend()
    {
        var path = Path.Combine(Path.GetTempPath(), "kotu-details-" + Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            using (ZipFile.Open(path, ZipArchiveMode.Create)) { }
            Assert.Equal(-1, ArchiveQuickInfo.TryGetZipCompressionPercent(path));
            Assert.Equal(-1, ArchiveQuickInfo.TryGetZipCompressionPercent(Path.ChangeExtension(path, ".7z")));
            Assert.Equal(-1, ArchiveQuickInfo.TryGetZipCompressionPercent(Path.ChangeExtension(path, ".rar")));
        }
        finally { File.Delete(path); }
    }
}
