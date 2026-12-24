using System.IO.Compression;
using System.Text;
using KOTU.Core.Routing;
using Xunit;

namespace KOTU.Module.Archive.Tests;

public class ArchivePreviewTests
{
    [Fact]
    public void PreviewRequiresVerifiedListingBeforeReadingAndChecksAgainBeforeReturning()
    {
        var listed = new ExplorerFileIdentity(10, default, default, FileAttributes.Archive);
        var changed = listed with { Length = 11 };
        int reads = 0;
        byte[] Read() { reads++; return [42]; }
        Assert.Throws<InvalidDataException>(() => ArchivePreviewSource.Read(null, () => listed, Read));
        Assert.Throws<InvalidDataException>(() => ArchivePreviewSource.Read(listed, () => null, Read));
        Assert.Throws<InvalidDataException>(() => ArchivePreviewSource.Read(listed, () => changed, Read));
        Assert.Equal(0, reads);
        Assert.Throws<InvalidDataException>(() =>
            ArchivePreviewSource.Read(listed, () => reads == 0 ? listed : changed, Read));
        Assert.Equal(1, reads);
        Assert.Equal(new byte[] { 42 }, ArchivePreviewSource.Read(listed, () => listed, Read));
        Assert.Equal(2, reads);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativePreviewReadsOneEncryptedEntryAndCreatesNoFiles(bool sevenZip)
    {
        var root = Directory.CreateTempSubdirectory("KOTU-preview-");
        try
        {
            var archive = Path.Combine(root.FullName, sevenZip ? "test.7z" : "test.zip");
            var first = Path.Combine(root.FullName, "a.txt");
            var second = Path.Combine(root.FullName, "b.txt");
            File.WriteAllText(first, "first");
            File.WriteAllText(second, "second");
            var backend = new SevenZipBackend();
            if (sevenZip) backend.Create7z([first, second], archive, "password");
            else backend.CreateZip([first, second], archive, "password");
            File.Delete(first);
            File.Delete(second);
            Assert.Throws<ArchivePasswordException>(() => backend.ReadPreview(archive, "b.txt", 6, null, default));
            var bytes = backend.ReadPreview(archive, "b.txt", 6, "password", default);
            Assert.Equal("second", ArchivePreview.DecodeText(bytes));
            Assert.Throws<InvalidDataException>(() => backend.ReadPreview(archive, "b.txt", 5, "password", default));
            Assert.Single(root.GetFileSystemInfos());
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public void DuplicateZipNamesCannotReturnAnArbitraryEntry()
    {
        var root = Directory.CreateTempSubdirectory("KOTU-preview-");
        try
        {
            var archive = Path.Combine(root.FullName, "duplicate.zip");
            using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
            {
                using (var first = zip.CreateEntry("dir/a.txt").Open()) first.Write("a"u8);
                using (var second = zip.CreateEntry("DIR/A.txt").Open()) second.Write("b"u8);
            }
            Assert.Throws<InvalidDataException>(() =>
                new SevenZipBackend().ReadPreview(archive, "dir/a.txt", 1, null, default));
        }
        finally { root.Delete(true); }
    }

    [Theory]
    [InlineData("a.exe", 12)]
    [InlineData("../secret.txt", 1)]
    [InlineData("x/./a.txt", 1)]
    [InlineData("c:/a.jpg", 1)]
    [InlineData("/a.jpg", 1)]
    [InlineData("x\\..\\a.pdf", 1)]
    [InlineData("a.txt", -1)]
    [InlineData("a.txt", 1048577)]
    [InlineData("a.pdf", 33554433)]
    [InlineData("a.jpg", long.MaxValue)]
    public void InvalidNamesAndSizesAreRejectedBeforeOpening(string path, long size) =>
        Assert.Throws<InvalidDataException>(() => new SevenZipBackend().ReadPreview("", path, size, null, default));

    [Fact]
    public void TreeNormalizationCannotHideAbsoluteNames()
    {
        Assert.Throws<InvalidDataException>(() =>
            ArchivePreview.Find(new[] { "/a.txt" }, name => name, "a.txt", default));
        Assert.Equal("x\\a.txt", ArchivePreview.Find(new[] { "x\\a.txt", "a.txt" }, name => name, "x/a.txt", default));
    }

    [Fact]
    public void StreamRejectsOverrunsShortReadsAndCancellation()
    {
        using var source = new CancellationTokenSource();
        using var output = new PreviewOutput(2, source.Token);
        output.Write(new byte[1], 0, 1);
        Assert.Throws<InvalidDataException>(() => output.Complete());
        Assert.Throws<InvalidDataException>(() => output.Write(new byte[2], 0, 2));
        source.Cancel();
        Assert.Throws<OperationCanceledException>(() => output.Write(new byte[1], 0, 1));
        Assert.Throws<OperationCanceledException>(() => new SevenZipBackend().ReadPreview("", "a.txt", 1, null, source.Token));
    }

    [Fact]
    public void TextHonorsBomUtf8AndLegacyKoreanWhileRejectingBinary()
    {
        const string text = "한글\r\nEnglish";
        Assert.Equal(text, ArchivePreview.DecodeText(Encoding.UTF8.GetBytes(text)));
        foreach (var encoding in new[] { Encoding.UTF8, Encoding.Unicode, Encoding.BigEndianUnicode, Encoding.UTF32 })
            Assert.Equal(text, ArchivePreview.DecodeText([.. encoding.GetPreamble(), .. encoding.GetBytes(text)]));
        Assert.Equal(text, ArchivePreview.DecodeText(CodePagesEncodingProvider.Instance.GetEncoding(949)!.GetBytes(text)));
        Assert.Throws<InvalidDataException>(() => ArchivePreview.DecodeText([65, 0, 66]));
    }

    [Fact]
    public void RenderingBoundsBothDimensionsAndRejectsPixelBombs()
    {
        Assert.Equal((2048u, 1024u), ArchivePreviewRaster.Fit(6000, 3000, false));
        Assert.Equal((1u, 2048u), ArchivePreviewRaster.Fit(1, 32000, true));
        Assert.Throws<InvalidDataException>(() => ArchivePreviewRaster.Fit(8000, 8000, false));
        Assert.Throws<InvalidDataException>(() => ArchivePreviewRaster.Fit(double.NaN, 5, true));
    }
}
