using KOTU.Core.Routing;
using Xunit;

namespace KOTU.Core.Tests;

public partial class ExplorerFolderSizeTests
{
    [Fact]
    public async Task Comparison_preserves_nested_changes_across_list_refresh_reopen_and_restart_until_reset()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var child = files.Folder(files.Root, "nested");
        var growing = files.File(child, "data", 5);
        var removed = files.File(files.Root, "old", 40);
        using (var first = disk.Open())
        {
            Assert.Equal(ExplorerComparisonState.BaselineSaved, (await first.CompareAsync(files.Root)).State);
            files.Nodes[growing].Length = 15;
            files.Nodes[files.Root].Children.Remove(removed);
            var added = files.File(files.Root, "new", 4);
            disk.Watches.All[^1].Signal(growing);
            disk.Watches.All[^1].Signal(removed, structural: true);
            disk.Watches.All[^1].Signal(added, structural: true);
            Assert.Equal(19, (await first.GetAsync(files.Root)).Bytes);
            var result = await first.CompareAsync(files.Root);
            Assert.Equal(ExplorerComparisonState.Compared, result.State);
            Assert.Equal(45, result.Baseline!.Bytes);
            Assert.Equal(-26, result.Current.Bytes - result.Baseline!.Bytes);
            Assert.Equal(3, result.ChangedFiles);
            Assert.Collection(result.Largest!,
                item => Assert.Equal(new ExplorerFileSizeChange("old", 40, null), item),
                item => Assert.Equal(new ExplorerFileSizeChange(Path.Combine("nested", "data"), 5, 15), item),
                item => Assert.Equal(new ExplorerFileSizeChange("new", null, 4), item));
            Assert.Equal(3, (await first.CompareAsync(files.Root)).ChangedFiles);
        }
        using var next = disk.Open();
        Assert.Equal(3, (await next.CompareAsync(files.Root)).ChangedFiles);
        Assert.Equal(ExplorerComparisonState.BaselineSaved, (await next.CompareAsync(files.Root, true)).State);
        Assert.Empty((await next.CompareAsync(files.Root)).Largest!);
        files.Nodes[growing].Length++;
        disk.Change(growing, dataOnly: true);
        disk.Watches.All[^1].Signal(growing);
        Assert.Equal(1, Assert.Single((await next.CompareAsync(files.Root)).Largest!).Delta);
    }

    [Fact]
    public async Task Comparisons_alone_reuse_the_latest_journal_position_without_moving_the_baseline()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var a = files.File(files.Root, "a", 4);
        var b = files.File(files.Root, "b", 3);
        using (var first = disk.Open())
        {
            Assert.Equal(ExplorerComparisonState.BaselineSaved, (await first.CompareAsync(files.Root)).State);
            Assert.False(first.TryGetCached(files.Root, out _));
        }
        files.Nodes[a].Length = 9;
        disk.Change(a, dataOnly: true);
        using (var second = disk.Open())
            Assert.Equal(5, Assert.Single((await second.CompareAsync(files.Root)).Largest!).Delta);
        files.Nodes[b].Length = 1;
        disk.Change(b, dataOnly: true);
        using var third = disk.Open();
        var result = await third.CompareAsync(files.Root);
        Assert.Equal(7, result.Baseline!.Bytes);
        Assert.Equal(10, result.Current.Bytes);
        Assert.Equal((1, 2, 2), (files.EnumerationCount(files.Root), files.LengthCount(a), files.LengthCount(b)));
        // 같은 핸들에 대한 후속 쓰기로 저널 레코드가 늘지 않아도 감시 통지가 우선이다.
        files.Nodes[b].Length = 6;
        disk.Watches.All[^1].Signal(b);
        Assert.Equal(15, (await third.CompareAsync(files.Root)).Current.Bytes);
        Assert.Equal((1, 2, 3), (files.EnumerationCount(files.Root), files.LengthCount(a), files.LengthCount(b)));
        Assert.False(third.TryGetCached(files.Root, out _));
    }

    [Fact]
    public async Task Comparison_reuses_a_verified_listing_and_reads_only_the_changed_file_after_restart()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var changed = files.File(files.Root, "changed", 6);
        var stable = files.File(files.Root, "stable", 3);
        using (var first = disk.Open())
        {
            Assert.Equal(9, (await first.GetAsync(files.Root)).Bytes);
            Assert.Equal(ExplorerComparisonState.BaselineSaved, (await first.CompareAsync(files.Root)).State);
        }
        files.Nodes[changed].Length = 20;
        disk.Change(changed, dataOnly: true);
        using var next = disk.Open();
        Assert.Equal(14, Assert.Single((await next.CompareAsync(files.Root)).Largest!).Delta);
        Assert.Equal(1, files.EnumerationCount(files.Root));
        Assert.Equal(1, files.LengthCount(stable));
        Assert.Equal(2, files.LengthCount(changed));
    }

    [Fact]
    public async Task Zero_net_change_keeps_both_directions_and_counts_files_beyond_the_display_limit()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var shrunk = files.File(files.Root, "shrunk", 66);
        using var service = disk.Open();
        await service.CompareAsync(files.Root);
        files.Nodes[shrunk].Length = 0;
        for (var i = 0; i <= 11; ++i) files.File(files.Root, $"new-{i}", i);
        disk.Watches.All[^1].Signal(shrunk);
        disk.Watches.All[^1].Signal(files.Root, structural: true);
        var result = await service.CompareAsync(files.Root);
        Assert.Equal(result.Current.Bytes, result.Baseline!.Bytes);
        Assert.Equal(13, result.ChangedFiles);
        Assert.Equal(ExplorerFolderSizeService.MaximumItems, result.Largest!.Count);
        Assert.Equal(-66, result.Largest![0].Delta);
        Assert.Equal(11, result.Largest![1].Delta);
    }

    [Fact]
    public async Task Excluded_files_failed_protection_and_cancellation_never_replace_a_good_baseline()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var path = files.File(files.Root, "data", 8);
        using var service = disk.Open();
        await service.CompareAsync(files.Root);
        files.Nodes[path].Length = 12;
        files.ListedAttributes[path] = FileAttributes.Offline;
        disk.Watches.All[^1].Signal(path, structural: true);
        var partial = await service.CompareAsync(files.Root, true);
        Assert.Equal(ExplorerComparisonState.Incomplete, partial.State);
        Assert.Equal(1, partial.Current.Issues.CloudPlaceholder);
        Assert.Equal(1, files.LengthCount(path));
        files.ListedAttributes.Clear();
        disk.Watches.All[^1].Signal(path, structural: true);
        disk.RefuseWrites = true;
        Assert.Equal(ExplorerComparisonState.SaveFailed, (await service.CompareAsync(files.Root, true)).State);
        disk.RefuseWrites = false;
        using var cancellation = new CancellationTokenSource();
        files.BeforeLength = _ => cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.CompareAsync(files.Root, true, cancellation.Token));
        files.BeforeLength = null;
        Assert.Equal(4, Assert.Single((await service.CompareAsync(files.Root)).Largest!).Delta);
    }

    [Fact]
    public async Task Changes_during_the_scan_and_overlapping_cache_paths_cannot_create_baselines()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var path = files.File(files.Root, "data", 11);
        using (var overlapping = disk.Open(Path.Combine(files.Root, "Cache")))
            Assert.Equal(ExplorerComparisonState.NoSnapshot, (await overlapping.CompareAsync(files.Root)).State);
        using var service = disk.Open();
        files.BeforeLength = _ => disk.Watches.All[^1].Signal(path);
        var result = await service.CompareAsync(files.Root);
        Assert.Equal(ExplorerComparisonState.Incomplete, result.State);
        Assert.Equal(1, result.Current.Issues.Changed);
        Assert.False(Directory.Exists(disk.DirectoryPath));
    }

    [Fact]
    public async Task A_replaced_root_or_evicted_snapshot_starts_a_new_baseline_instead_of_reporting_deletions()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        files.File(files.Root, "gone", 10);
        using var service = disk.Open();
        await service.CompareAsync(files.Root);
        files.Nodes[files.Root].Children.Clear();
        disk.ReplaceId(files.Root);
        Assert.Equal(ExplorerComparisonState.BaselineSaved, (await service.CompareAsync(files.Root)).State);
        var cached = Directory.GetFiles(disk.DirectoryPath, "*.bin");
        Assert.Equal(2, cached.Length);
        foreach (var file in cached) File.Delete(file);
        var added = files.File(files.Root, "added", 5);
        disk.Watches.All[^1].Signal(added, structural: true);
        var result = await service.CompareAsync(files.Root);
        Assert.Equal(ExplorerComparisonState.BaselineSaved, result.State);
        Assert.Null(result.Baseline);
        Assert.Equal(5, result.Current.Bytes);
    }
}
