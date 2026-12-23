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
            var warmed = ArchiveQuickInfo.SmallZipRows(path, default);
            Assert.NotNull(warmed);
            Assert.Equal(selected.ToArray(), warmed.ToArray());
            Assert.Empty(ArchiveQuickInfo.BuildRows(path, recheck: () => false));
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            Assert.Throws<OperationCanceledException>(() => ArchiveQuickInfo.TryGetZipCompressionPercent(path, cancellation.Token));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Warmup_rejects_too_many_entries_oversized_or_malformed_zip_and_other_backends()
    {
        var path = Path.Combine(Path.GetTempPath(), "kotu-warm-" + Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
                for (var i = 0; i < 257; i++) zip.CreateEntry($"{i}.txt");
            Assert.Null(ArchiveQuickInfo.SmallZipRows(path, default));
            Assert.Null(ArchiveQuickInfo.SmallZipRows(Path.ChangeExtension(path, ".7z"), default));
            File.WriteAllBytes(path, new byte[128 * 1024 + 1]);
            Assert.Null(ArchiveQuickInfo.SmallZipRows(path, default));
            File.WriteAllBytes(path, new byte[22]);
            Assert.Null(ArchiveQuickInfo.SmallZipRows(path, default));
            Assert.Throws<OperationCanceledException>(() => ArchiveQuickInfo.SmallZipRows(path, new(true)));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Warmup_uses_only_directory_statistics_for_nested_entries()
    {
        var path = Path.Combine(Path.GetTempPath(), "kotu-warm-" + Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                zip.CreateEntry("a/");
                for (var i = 0; i < 25; i++)
                {
                    using var output = zip.CreateEntry($"a/{i}.txt").Open();
                    output.WriteByte(42);
                }
            }
            var selected = ArchiveQuickInfo.BuildRows(path, recheck: () => true);
            var warmed = ArchiveQuickInfo.SmallZipRows(path, default);
            Assert.NotNull(warmed);
            Assert.Equal(selected.ToArray(), warmed.ToArray());
            Assert.Contains(warmed, row => row.Label == "Files" && row.Value == "25");
            Assert.Contains(warmed, row => row.Label == "Folders" && row.Value == "1");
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
