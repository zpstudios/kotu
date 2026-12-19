using KOTU.App;
using KOTU.Core.Routing;
using Xunit;

namespace KOTU.Core.Tests;

public partial class ExplorerFolderSizeTests
{
    [Fact]
    public async Task Partial_list_size_leads_with_marker_and_explains_actual_exclusions_before_snapshot()
    {
        var files = new FakeFiles();
        const long bytes = 810 * 1024 * 1024 + 734003;
        files.File(files.Root, "local", bytes);
        var online = files.File(files.Root, "online", 1000);
        var recall = files.Folder(files.Root, "recall");
        var link = files.Folder(files.Root, "link");
        files.ListedAttributes[online] = FileAttributes.Offline | FileAttributes.ReparsePoint;
        files.ListedAttributes[recall] = FileAttributes.Directory | (FileAttributes)0x400000;
        files.ListedAttributes[link] = FileAttributes.Directory | FileAttributes.ReparsePoint;
        using var sizes = new ExplorerFolderSizeService(files);
        var result = await sizes.GetAsync(files.Root);

        Assert.Equal(bytes, result.Bytes);
        Assert.Equal(0, files.LengthCount(online));
        Assert.Equal(0, files.EnumerationCount(recall));
        Assert.Equal(0, files.EnumerationCount(link));
        Assert.Equal($"* {810.7:0.#} MB", ExplorerFolderSizeText.ListSize(result, compact: false));
        Assert.Equal("*811MB", ExplorerFolderSizeText.ListSize(result, compact: true));
        Assert.EndsWith(" MB (partial)", ExplorerFolderSizeText.Size(result));
        var tip = ExplorerFolderSizeText.Tooltip(result);
        Assert.StartsWith($"Partial size · {bytes:N0} bytes counted", tip);
        var snapshot = ExplorerFolderSizeText.Snapshot(result);
        Assert.Contains(snapshot, tip);
        var reasons = tip[..tip.IndexOf(snapshot, StringComparison.Ordinal)];
        Assert.Contains("Online-only or recall required items skipped: 2", reasons);
        Assert.Contains("Links or other reparse points skipped: 1", reasons);
        Assert.DoesNotContain("Access denied", tip);
    }

    [Fact]
    public void Partial_zero_complete_zero_and_unavailable_have_distinct_labels_and_descriptions()
    {
        var when = DateTimeOffset.UtcNow;
        var empty = new ExplorerFolderSize(0, ExplorerSizeStatus.Complete, new(), when, when);
        var partial = empty with { Status = ExplorerSizeStatus.Partial, Issues = new(Missing: 1) };
        var denied = empty with { Status = ExplorerSizeStatus.Unavailable, Issues = new(AccessDenied: 1) };
        foreach (var compact in new[] { false, true })
        {
            Assert.Equal("0 B", ExplorerFolderSizeText.ListSize(empty, compact));
            Assert.Equal("* 0 B", ExplorerFolderSizeText.ListSize(partial, compact));
            Assert.Equal(compact ? "N/A" : "Unavailable", ExplorerFolderSizeText.ListSize(denied, compact));
        }
        Assert.DoesNotContain("Partial", ExplorerFolderSizeText.Tooltip(empty));
        Assert.Contains("Missing items: 1", ExplorerFolderSizeText.Tooltip(partial));
        Assert.Contains("Access denied: 1", ExplorerFolderSizeText.Tooltip(denied));
        Assert.DoesNotContain("0 bytes", ExplorerFolderSizeText.Tooltip(denied));
    }

    [Theory]
    [InlineData(1, "* 1 B")]
    [InlineData(1023, "* 1023 B")]
    [InlineData(1024, "*1KB")]
    [InlineData(999 * 1024, "*999KB")]
    [InlineData(1024 * 1024 - 1, "*1MB")]
    [InlineData(1L << 40, "*1TB")]
    [InlineData(long.MaxValue, "*8EB")]
    public void Compact_list_size_keeps_marker_and_unit_at_boundaries(long bytes, string expected)
    {
        var when = DateTimeOffset.UtcNow;
        var value = new ExplorerFolderSize(bytes, ExplorerSizeStatus.Partial, new(Missing: 1), when, when);
        Assert.Equal(expected, ExplorerFolderSizeText.ListSize(value, compact: true));
        Assert.Contains($"{bytes:N0} bytes counted", ExplorerFolderSizeText.Tooltip(value));
        var complete = value with { Status = ExplorerSizeStatus.Complete, Issues = new() };
        Assert.Equal(expected[1..].TrimStart(), ExplorerFolderSizeText.ListSize(complete, compact: true));
    }
}
