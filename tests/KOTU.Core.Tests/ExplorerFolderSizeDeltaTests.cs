using System.Text.Json;
using KOTU.Core.Routing;
using Xunit;

namespace KOTU.Core.Tests;

public partial class ExplorerFolderSizeTests
{
    [Theory]
    [InlineData(24)]
    [InlineData(8192)]
    public async Task Restart_and_live_writes_read_one_length_and_promote_the_previous_eleventh_item(int count)
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var paths = Enumerable.Range(1, count).Select(i => files.File(files.Root, $"entry-{i:D5}", i)).ToArray();
        long total = (long)count * (count + 1) / 2;
        using (var first = disk.Open())
        {
            var ranking = await first.GetLargestAsync(files.Root);
            Assert.Equal(total, ranking.Total.Bytes);
            Assert.Equal(paths[^1], ranking.Items[0].Path);
            Assert.True(first.LastReuse!.Saved);
        }
        files.Nodes[paths[^1]].Length = 0;
        disk.Change(paths[^1], dataOnly: true);
        total -= count;
        using (var live = disk.Open())
        {
            var ranking = await live.GetLargestAsync(files.Root);
            Assert.Equal(total, ranking.Total.Bytes);
            Assert.Equal(Enumerable.Reverse(paths).Skip(1).Take(10), ranking.Items.Select(item => item.Path));
            Assert.Equal(new ExplorerSizeReuse("Journal", 0, 0, 1, true), live.LastReuse);
            Assert.Equal(count + 1, paths.Sum(files.LengthCount));
            Assert.Equal(2, files.LengthCount(paths[^1]));

            // 직계 요약 상한을 넘긴 뒤쪽 이름을 올린다. 다음 쓰기는 같은 핸들의 합쳐진 USN을 모사한다.
            var changed = paths[^12];
            files.Nodes[changed].Length = count + 50;
            total += 61;
            disk.Change(changed, dataOnly: true);
            var watch = disk.Watches.All[^1];
            watch.Signal(changed);
            var grown = await live.GetLargestAsync(files.Root);
            Assert.Equal(total, grown.Total.Bytes);
            Assert.Equal(changed, grown.Items[0].Path);
            Assert.Equal(new ExplorerSizeReuse("Live", 0, 0, 1, true), live.LastReuse);
            files.Nodes[paths[^1]].Length = count + 100;
            total += count + 100;
            watch.Signal(paths[^1]);
            var repeated = await live.GetLargestAsync(files.Root);
            Assert.Equal(total, repeated.Total.Bytes);
            Assert.Equal(paths[^1], repeated.Items[0].Path);
            Assert.Equal(new ExplorerSizeReuse("Live", 0, 0, 1, true), live.LastReuse);
        }
        using var next = disk.Open();
        Assert.Equal(total, (await next.GetAsync(files.Root)).Bytes);
        Assert.Equal(new ExplorerSizeReuse("Journal", 1, 0, 0, true), next.LastReuse);
        Assert.Equal(1, files.EnumerationCount(files.Root));
        Assert.Equal(count + 3, paths.Sum(files.LengthCount));
        Assert.Equal(3, files.LengthCount(paths[^1]));
        Assert.Equal(2, files.LengthCount(paths[^12]));
    }

    [Fact]
    public async Task Differences_reach_each_ancestor_and_reorder_direct_children_without_enumeration()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var left = files.Folder(files.Root, "left");
        var deep = files.Folder(left, "deep");
        var data = files.File(deep, "data", 3);
        var stable = files.File(left, "stable", 5);
        var right = files.Folder(files.Root, "right");
        var other = files.File(right, "other", 12);
        using (var first = disk.Open()) Assert.Equal(20, (await first.GetAsync(files.Root)).Bytes);
        files.Nodes[data].Length = 11;
        disk.Change(data, dataOnly: true);
        using var edited = disk.Open();
        var ranking = await edited.GetLargestAsync(files.Root);
        Assert.Equal(28, ranking.Total.Bytes);
        Assert.Equal(left, ranking.Items[0].Path);
        Assert.Equal(16, ranking.Items[0].Size.Bytes);
        Assert.Equal(new ExplorerSizeReuse("Journal", 1, 0, 1, true), edited.LastReuse);
        var nested = await edited.GetLargestAsync(left);
        Assert.Equal(16, nested.Total.Bytes);
        Assert.Equal(deep, nested.Items[0].Path);
        Assert.Equal(11, nested.Items[0].Size.Bytes);
        Assert.Equal(1, files.LengthCount(stable));
        Assert.Equal(1, files.LengthCount(other));
        Assert.Equal(2, files.LengthCount(data));
        foreach (var dir in new[] { files.Root, left, deep, right })
            Assert.Equal(1, files.EnumerationCount(dir));
    }

    [Fact]
    public async Task Structural_changes_check_both_parents_without_opening_unrelated_files()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var left = files.Folder(files.Root, "left");
        var right = files.Folder(files.Root, "right");
        var stable = Enumerable.Range(0, 48)
            .Select(i => files.File(i < 24 ? left : right, $"stable-{i}", 1)).ToArray();
        var old = files.File(left, "old", 7);
        var removed = files.File(right, "remove", 6);
        var replaced = files.File(left, "same-name", 4);
        using (var first = disk.Open()) Assert.Equal(65, (await first.GetAsync(files.Root)).Bytes);
        files.Nodes[left].Children.Remove(old);
        files.Nodes[right].Children.Remove(removed);
        var moved = files.File(right, "moved", 7);
        var created = files.File(left, "created", 9);
        disk.Change(old);
        disk.MoveId(old, moved);
        disk.Change(moved);
        disk.Change(removed);
        disk.Change(created);
        disk.Change(replaced);
        disk.ReplaceId(replaced);
        disk.Change(replaced);
        using (var after = disk.Open())
        {
            var ranking = await after.GetLargestAsync(files.Root);
            Assert.Equal(68, ranking.Total.Bytes);
            Assert.Equal(37, ranking.Items[0].Size.Bytes);
            Assert.Equal(31, ranking.Items[1].Size.Bytes);
            Assert.True(after.LastReuse!.Saved);
            Assert.Equal(3, after.LastReuse.LengthReads);
            Assert.Equal(2, files.EnumerationCount(left));
            Assert.Equal(2, files.EnumerationCount(right));
            Assert.Equal(2, files.LengthCount(replaced));
        }
        files.Nodes[replaced].Length = 20;
        disk.Change(replaced, dataOnly: true);
        using var restarted = disk.Open();
        Assert.Equal(84, (await restarted.GetAsync(files.Root)).Bytes);
        Assert.Equal(0, restarted.LastReuse!.EnumeratedFolders);
        Assert.Equal(1, restarted.LastReuse.LengthReads);
        Assert.All(stable, file => Assert.Equal(1, files.LengthCount(file)));
    }

    [Fact]
    public async Task A_notification_during_a_delta_invalidates_the_second_file_before_saving()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var first = files.File(files.Root, "first", 2);
        var second = files.File(files.Root, "second", 3);
        using (var active = disk.Open())
        {
            Assert.Equal(5, (await active.GetAsync(files.Root)).Bytes);
            var watch = Assert.Single(disk.Watches.All);
            files.Nodes[first].Length = 20;
            watch.Signal(first);
            files.BeforeLength = path =>
            {
                if (path != first) return;
                files.BeforeLength = null;
                files.Nodes[second].Length = 30;
                watch.Signal(second);
            };
            Assert.Equal(50, (await active.GetAsync(files.Root)).Bytes);
            Assert.True(active.LastReuse!.Saved);
        }
        using var restart = disk.Open();
        Assert.Equal(50, (await restart.GetAsync(files.Root)).Bytes);
        Assert.Equal(0, restart.LastReuse!.LengthReads);
    }

    [Fact]
    public async Task Older_snapshot_without_a_generation_and_a_failed_save_cannot_overwrite_a_live_edit()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var first = files.File(files.Root, "first", 4);
        var second = files.File(files.Root, "second", 8);
        using (var initial = disk.Open()) Assert.Equal(12, (await initial.GetAsync(files.Root)).Bytes);
        var path = Assert.Single(Directory.GetFiles(disk.DirectoryPath, "*.bin"));
        var legacy = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllBytes(path))!;
        Assert.True(legacy.Remove("Generation"));
        File.WriteAllBytes(path, JsonSerializer.SerializeToUtf8Bytes(legacy));
        using (var live = disk.Open())
        {
            Assert.Equal(12, (await live.GetAsync(files.Root)).Bytes);
            Assert.True(live.LastReuse!.Saved);
            disk.RefuseWrites = true;
            files.Nodes[first].Length = 40;
            disk.Watches.All[^1].Signal(first);
            Assert.Equal(48, (await live.GetAsync(files.Root)).Bytes);
            Assert.False(live.LastReuse!.Saved);
            disk.RefuseWrites = false;
            files.Nodes[second].Length = 80;
            disk.Watches.All[^1].Signal(second);
            Assert.Equal(120, (await live.GetAsync(files.Root)).Bytes);
            Assert.True(live.LastReuse!.Saved);
        }
        using var restart = disk.Open();
        Assert.Equal(120, (await restart.GetAsync(files.Root)).Bytes);
    }

    [Fact]
    public async Task Offline_write_through_a_hard_link_updates_all_names_and_preserves_ordinary_siblings()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var a = files.File(files.Root, "a", 5);
        var b = files.File(files.Root, "b", 5);
        var stable = files.File(files.Root, "stable", 2);
        disk.Link(a, b, linkFlag: true);
        using (var first = disk.Open()) Assert.Equal(12, (await first.GetAsync(files.Root)).Bytes);
        files.Nodes[b].Length = 17;
        disk.Change(b, dataOnly: true);
        using var next = disk.Open();
        Assert.Equal(36, (await next.GetAsync(files.Root)).Bytes);
        Assert.Equal(2, files.LengthCount(a));
        Assert.Equal(2, files.LengthCount(b));
        Assert.Equal(1, files.LengthCount(stable));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Unrelated_hard_links_do_not_expand_single_file_changes_after_restart_or_while_live(
        bool separate)
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var regular = Enumerable.Range(0, 24).Select(i => files.File(files.Root, $"regular-{i}", 1)).ToArray();
        var a = files.File(files.Root, "a", 5);
        var other = separate ? files.Folder(files.Root, "other") : files.Root;
        var b = files.File(other, "b", 5);
        disk.Link(a, b, linkFlag: true);
        using (var first = disk.Open()) Assert.Equal(34, (await first.GetAsync(files.Root)).Bytes);
        files.Nodes[regular[0]].Length = 19;
        disk.Change(regular[0], dataOnly: true);
        using (var live = disk.Open())
        {
            Assert.Equal(52, (await live.GetAsync(files.Root)).Bytes);
            Assert.Equal(0, live.LastReuse!.EnumeratedFolders);
            Assert.Equal(1, live.LastReuse.LengthReads);
            Assert.Equal(25, regular.Sum(files.LengthCount));
            var watch = disk.Watches.All[^1];
            files.Nodes[regular[1]].Length = 30;
            disk.Change(regular[1], dataOnly: true);
            watch.Signal(regular[1]);
            Assert.Equal(81, (await live.GetAsync(files.Root)).Bytes);
            Assert.Equal(0, live.LastReuse!.EnumeratedFolders);
            Assert.Equal(1, live.LastReuse.LengthReads);
            files.Nodes[regular[2]].Length = 2;
            watch.Signal(regular[2]);
            Assert.Equal(82, (await live.GetAsync(files.Root)).Bytes);
            Assert.Equal(0, live.LastReuse!.EnumeratedFolders);
            Assert.Equal(1, live.LastReuse.LengthReads);
            Assert.Equal(27, regular.Sum(files.LengthCount));
            Assert.Equal(1, files.LengthCount(a));
            Assert.Equal(1, files.LengthCount(b));
            Assert.Equal(1, files.EnumerationCount(files.Root));
            Assert.Equal(1, files.EnumerationCount(other));

            // 이번에는 별칭 한쪽의 감시 통지만 들어온다. 두 이름 모두 다시 확인해야 한다.
            files.Nodes[b].Length = 17;
            watch.Signal(b);
            Assert.Equal(106, (await live.GetAsync(files.Root)).Bytes);
            Assert.True(live.LastReuse!.Saved);
            Assert.Equal(2, files.LengthCount(a));
            Assert.Equal(2, files.LengthCount(b));
            Assert.Equal(27, regular.Sum(files.LengthCount));
        }
        using var next = disk.Open();
        Assert.Equal(106, (await next.GetAsync(files.Root)).Bytes);
        Assert.Equal(0, next.LastReuse!.LengthReads);
    }

    [Fact]
    public async Task A_write_in_a_sibling_row_of_the_shared_watch_rechecks_an_external_alias()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var left = files.Folder(files.Root, "left");
        var right = files.Folder(files.Root, "right");
        var a = files.File(left, "a", 5);
        var b = files.File(right, "b", 5);
        var stable = files.File(left, "stable", 4);
        disk.Link(a, b, linkFlag: true);
        using var live = disk.Open();
        live.Refresh(files.Root);
        Assert.Equal(9, (await live.GetAsync(left)).Bytes);
        var watch = Assert.Single(disk.Watches.All);
        Assert.Equal(files.Root, watch.Root);
        files.Nodes[b].Length = 30;
        watch.Signal(b);
        Assert.Equal(34, (await live.GetAsync(left)).Bytes);
        Assert.Equal(2, files.LengthCount(a));
        Assert.Equal(1, files.LengthCount(stable));
    }

    [Fact]
    public async Task An_unidentified_file_is_rechecked_even_if_only_a_different_id_was_logged()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var unknown = files.File(files.Root, "unknown", 1);
        var edited = files.File(files.Root, "edited", 2);
        var stable = files.File(files.Root, "stable", 3);
        disk.ClearId(unknown);
        using (var first = disk.Open()) Assert.Equal(6, (await first.GetAsync(files.Root)).Bytes);
        files.Nodes[unknown].Length = 20;
        files.Nodes[edited].Length = 10;
        disk.Change(edited, dataOnly: true);
        using var restart = disk.Open();
        Assert.Equal(33, (await restart.GetAsync(files.Root)).Bytes);
        Assert.Equal(2, files.LengthCount(unknown));
        Assert.Equal(2, files.LengthCount(edited));
        Assert.Equal(1, files.LengthCount(stable));
    }
}
