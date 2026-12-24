using KOTU.Core.Routing;
using Xunit;

namespace KOTU.Core.Tests;

public sealed class ExplorerFileSearchTests
{
    [Fact]
    public void Filters_are_combined_with_inclusive_local_dates_and_case_insensitive_names()
    {
        var query = new ExplorerFileSearch(" 메모 ", ".txt, *.MD;log", "2", "6", "2026-12-01", "2026-12-03");
        var first = new DateTime(2026, 12, 1);
        Assert.True(query.Matches("내 메모.TXT", 2, first));
        Assert.True(query.Matches("메모.md", 6, first.AddDays(3).AddTicks(-1)));
        Assert.True(query.Matches("메모.Log", 4, first.AddHours(12)));
        Assert.False(query.Matches("메모.TXT", 1, first));
        Assert.False(query.Matches("메모.TXT", 7, first));
        Assert.False(query.Matches("메모.TXT", 4, first.AddTicks(-1)));
        Assert.False(query.Matches("메모.TXT", 4, first.AddDays(3)));
        Assert.False(query.Matches("메모.TXT.bak", 4, first));
        Assert.False(query.Matches("다른 이름.TXT", 4, first));
    }

    [Theory]
    [InlineData("", "-1", "", "", "")]
    [InlineData("", "9", "8", "", "")]
    [InlineData("", "", "9223372036854775808", "", "")]
    [InlineData("", "", "", "2026-02-29", "")]
    [InlineData("", "", "", "2026-12-01", "2026-11-30")]
    [InlineData("*.t?t", "", "", "", "")]
    public void Invalid_filters_are_rejected_before_scanning(string extensions, string min, string max, string from, string to) =>
        Assert.Throws<FormatException>(() => new ExplorerFileSearch("", extensions, min, max, from, to));

    [Fact]
    public async Task Unverified_links_network_and_recall_attributes_are_refused()
    {
        foreach (var attr in new[] { FileAttributes.ReparsePoint, FileAttributes.Offline,
                     (FileAttributes)0x40000, (FileAttributes)0x400000 })
        {
            Assert.False(ExplorerFileSearch.Safe(attr | FileAttributes.Directory));
            Assert.False(ExplorerFileSearch.Safe(attr | FileAttributes.Normal));
        }
        Assert.False(ExplorerFileSearch.Safe(0));
        Assert.False(await ExplorerFileSearch.CanUseAsync(new(@"\\server\share\dir", "dir", true, 0,
            default, default, Attributes: FileAttributes.Directory)));
    }

    [Fact]
    public async Task Recursive_batches_keep_distinct_paths_and_recheck_before_activation()
    {
        var root = Directory.CreateTempSubdirectory("kotu-search-");
        try
        {
            var child = root.CreateSubdirectory("nested");
            var original = Path.Combine(root.FullName, "Report.txt");
            var other = Path.Combine(child.FullName, "Report.txt");
            File.WriteAllText(original, "OK");
            File.WriteAllText(other, "OK");
            File.WriteAllText(Path.Combine(child.FullName, "Report.zip"), "OK");
            File.WriteAllText(Path.Combine(child.FullName, "Report-too-big.txt"), "LONG");
            var query = new ExplorerFileSearch("rep", "TXT", "2", "2", "", "");
            var results = new List<ExplorerListing.Entry>();
            await foreach (var batch in query.FindAsync(Folder(root), false))
            {
                Assert.False(batch.Limited);
                Assert.Equal(0, batch.Skipped);
                results.AddRange(batch.Files);
            }
            Assert.Equal(new[] { original, other }, results.Select(file => file.Path));
            Assert.True(await ExplorerFileSearch.CanUseAsync(results[1]));
            File.AppendAllText(other, "changed");
            Assert.False(await ExplorerFileSearch.CanUseAsync(results[1]));
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public async Task Cancellation_discards_buffered_batches_and_the_next_query_starts_clean()
    {
        var root = Directory.CreateTempSubdirectory("kotu-search-");
        try
        {
            for (var i = 0; i < 150; i++) File.WriteAllText(Path.Combine(root.FullName, $"item{i}"), "");
            var folder = Folder(root);
            using var cancel = new CancellationTokenSource();
            var query = new ExplorerFileSearch("", "", "", "", "", "");
            await using var scan = query.FindAsync(folder, false, cancel.Token).GetAsyncEnumerator();
            Assert.True(await scan.MoveNextAsync());
            Assert.InRange(scan.Current.Files.Count, 1, 64);
            cancel.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => { await scan.MoveNextAsync(); });
            var next = new ExplorerFileSearch("item149", "", "0", "0", "", "");
            var results = new List<ExplorerListing.Entry>();
            await foreach (var batch in next.FindAsync(folder, false)) results.AddRange(batch.Files);
            Assert.Equal("item149", Assert.Single(results).Name);
        }
        finally { root.Delete(true); }
    }

    private static ExplorerListing.Entry Folder(DirectoryInfo root)
    {
        root.Refresh();
        return new(root.FullName, root.Name, true, 0, root.LastWriteTime, root.CreationTime, Attributes: root.Attributes);
    }
}
