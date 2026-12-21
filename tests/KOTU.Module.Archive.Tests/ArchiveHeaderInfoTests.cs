using Xunit;

namespace KOTU.Module.Archive.Tests;

public class ArchiveHeaderInfoTests
{
    [Theory]
    [InlineData("report.ZiP", "ZIP archive")]
    [InlineData("data.7z", "7Z archive")]
    [InlineData("part.part01.rar", "RAR archive")]
    [InlineData("data.tar", "TAR archive")]
    [InlineData("report.gz", "GZ archive")]
    [InlineData("report.tgz", "TGZ archive")]
    [InlineData("data.Tar.Gz", "TAR.GZ archive")]
    [InlineData("data.tar.bz2", "TAR.BZ2 archive")]
    [InlineData("data.tar.xz", "TAR.XZ archive")]
    [InlineData("split.7z.001", "Archive")]
    [InlineData("split.z01", "Archive")]
    [InlineData("setup.zip.exe", "Archive")]
    [InlineData("unnamed", "Archive")]
    public void Open_archive_identifies_supported_suffix_and_direct_file(string name, string kind)
    {
        var root = ArchiveEntryTree.Build([new("notes.txt", false, 42, default)]);
        var header = ArchiveHeaderInfo.Create(Path.Combine("outside", name), root, 0);
        Assert.Equal(name, header.Location);
        Assert.Equal(kind + " · 1 file", header.Summary);
    }

    [Fact]
    public void Navigation_counts_visible_children_including_implicit_folders_and_returns_to_root()
    {
        var root = ArchiveEntryTree.Build([
            new(@"자료\사진\a.jpg", false, 1, default),
            new("자료/사진/b.jpg", false, 2, default),
            new("자료/a.txt", false, 3, default),
            new("empty/", true, 0, default),
        ]);
        var nested = root.Children.Single(node => node.Name == "자료");
        var photos = nested.Children.Single(node => node.Name == "사진");
        var empty = root.Children.Single(node => node.Name == "empty");
        var file = new string('a', 160) + ".zip";
        var first = ArchiveHeaderInfo.Create(file, root, 2);
        Assert.Equal("ZIP archive · 2 folders", first.Summary);
        Assert.Equal("ZIP archive · 1 folder · 1 file", ArchiveHeaderInfo.Create(file, nested, 1).Summary);
        var current = ArchiveHeaderInfo.Create(file, photos, 0);
        Assert.Equal(file + " / 자료 / 사진", current.Location);
        Assert.Equal("ZIP archive · 2 files", current.Summary);
        Assert.Equal("ZIP archive · Empty", ArchiveHeaderInfo.Create(file, empty, 0).Summary);
        Assert.Equal(first, ArchiveHeaderInfo.Create(file, root, 2));
    }

    [Fact]
    public void Empty_archive_has_its_own_identity()
    {
        var header = ArchiveHeaderInfo.Create("새 파일.zip", ArchiveEntryTree.Build([]), 0);
        Assert.Equal("새 파일.zip", header.Location);
        Assert.Equal("ZIP archive · Empty", header.Summary);
    }
}
