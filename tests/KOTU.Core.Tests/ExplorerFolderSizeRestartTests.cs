using KOTU.Core.Routing;
using Xunit;

namespace KOTU.Core.Tests;

public partial class ExplorerFolderSizeTests
{
    [Fact]
    public async Task Restart_reuses_the_entire_unchanged_tree_and_only_reopens_the_edited_branch()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var left = files.Folder(files.Root, "left");
        var deep = files.Folder(left, "deep");
        var leaf = files.File(deep, "small", 7);
        var right = files.Folder(files.Root, "right");
        var stable = files.File(right, "large", 50);
        using (var first = disk.Open())
        {
            Assert.Equal(57, (await first.GetAsync(files.Root)).Bytes);
            Assert.True(first.LastReuse!.Saved);
        }
        using (var again = disk.Open())
        {
            var rank = await again.GetLargestAsync(files.Root);
            Assert.Equal(57, rank.Total.Bytes);
            Assert.Equal("right", rank.Items[0].Name);
            Assert.Equal(new ExplorerSizeReuse("Journal", 4, 0, 0, true), again.LastReuse);
        }
        files.Nodes[leaf].Length = 70;
        disk.Change(leaf);
        using (var edited = disk.Open())
        {
            var rank = await edited.GetLargestAsync(files.Root);
            Assert.Equal(120, rank.Total.Bytes);
            Assert.Equal("left", rank.Items[0].Name);
            Assert.Equal(new ExplorerSizeReuse("Journal", 1, 3, 1, true), edited.LastReuse);
            Assert.Equal(1, files.EnumerationCount(right));
            Assert.Equal(1, files.LengthCount(stable));
            Assert.Equal(2, files.LengthCount(leaf));
        }
        using var next = disk.Open();
        Assert.Equal(120, (await next.GetAsync(files.Root)).Bytes);
        Assert.Equal(0, next.LastReuse!.EnumeratedFolders);
    }

    [Fact]
    public async Task Restart_handles_moves_deletions_and_same_name_directory_replacements()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var source = files.Folder(files.Root, "source");
        var target = files.Folder(files.Root, "target");
        var old = files.File(source, "file", 22);
        var obsolete = files.File(target, "old", 12);
        using (var first = disk.Open()) Assert.Equal(34, (await first.GetAsync(files.Root)).Bytes);
        files.Nodes[source].Children.Clear();
        files.Nodes[target].Children.Remove(obsolete);
        var moved = files.File(target, "new", 22);
        disk.Change(old);
        disk.Change(moved);
        disk.Change(obsolete);
        using (var next = disk.Open())
        {
            var ranking = await next.GetLargestAsync(files.Root);
            Assert.Equal(22, ranking.Total.Bytes);
            Assert.Equal("target", ranking.Items[0].Name);
            Assert.Equal(0, ranking.Items[1].Size.Bytes);
        }
        disk.Change(target);
        disk.ReplaceId(target);
        files.Nodes[moved].Length = 100;
        using var last = disk.Open();
        Assert.Equal(100, (await last.GetAsync(files.Root)).Bytes);
    }

    [Theory]
    [InlineData("unavailable")]
    [InlineData("wrapped")]
    [InlineData("replaced")]
    [InlineData("incomplete")]
    public async Task Broken_journal_continuity_validates_deep_metadata_before_reuse(string reason)
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var dir = files.Folder(files.Root, "left");
        var changed = files.File(dir, "data", 9);
        var right = files.Folder(files.Root, "other");
        files.File(right, "data", 17);
        using (var first = disk.Open()) Assert.Equal(26, (await first.GetAsync(files.Root)).Bytes);
        files.Nodes[changed].Length = 46;
        disk.Change(changed);
        switch (reason)
        {
            case "unavailable": disk.Available = false; break;
            case "wrapped": disk.First = 2; break;
            case "replaced": disk.Journal++; break;
            case "incomplete": disk.Lost = true; break;
        }
        using var next = disk.Open();
        Assert.Equal(63, (await next.GetAsync(files.Root)).Bytes);
        Assert.Equal("Metadata", next.LastReuse!.Mode);
        Assert.Equal(1, next.LastReuse.ReusedFolders);
        Assert.Equal(2, files.EnumerationCount(right));
        Assert.Equal(2, files.LengthCount(changed));
    }

    [Fact]
    public async Task Memory_eviction_does_not_hide_descendant_changes_and_moved_aliases_match_file_ids()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var dirs = Enumerable.Range(0, 320).Select(i => files.Folder(files.Root, $"tree-{i:D3}")).ToArray();
        var leaves = dirs.Select(path => files.File(path, "data", 10)).ToArray();
        using (var first = disk.Open()) Assert.Equal(3200, (await first.GetAsync(files.Root)).Bytes);
        files.Nodes[leaves[0]].Length = 91;
        // 다른 하드 링크 이름을 통해 내용이 바뀐 경우 캐시 밖의 부모만 기록되어도 파일 ID가 같다.
        disk.Change(leaves[0], Path.Combine(Path.GetTempPath(), "outside"));
        using var next = disk.Open();
        var rank = await next.GetLargestAsync(files.Root);
        Assert.Equal(3281, rank.Total.Bytes);
        Assert.Equal("tree-000", rank.Items[0].Name);
        Assert.Equal(321, leaves.Sum(files.LengthCount));
        Assert.Equal(321, dirs.Sum(files.EnumerationCount));
        Assert.True(next.LastReuse!.Saved);
    }

    [Fact]
    public async Task A_live_notification_wins_even_when_a_repeated_write_has_no_new_journal_record()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var child = files.Folder(files.Root, "child");
        var leaf = files.File(child, "data", 2);
        using var session = disk.Open();
        Assert.Equal(2, (await session.GetAsync(files.Root)).Bytes);
        files.Nodes[leaf].Length = 42;
        Assert.Single(disk.Watches.All).Signal(leaf);
        Assert.Equal(42, (await session.GetAsync(files.Root)).Bytes);
        Assert.True(session.LastReuse!.Saved);
        using var restart = disk.Open();
        Assert.Equal(42, (await restart.GetAsync(files.Root)).Bytes);
        Assert.Equal(0, restart.LastReuse!.EnumeratedFolders);
    }

    [Fact]
    public async Task A_settled_retry_saves_the_corrected_tree_with_the_original_start_cursor()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var first = files.Folder(files.Root, "first");
        var deep = files.Folder(first, "deep");
        var leaf = files.File(deep, "data", 5);
        var last = files.Folder(files.Root, "last");
        var other = files.File(last, "unrelated", 8);
        files.BeforeEnumerate = path =>
        {
            if (path != last || files.EnumerationCount(last) != 1) return;
            files.Nodes[leaf].Length = 55;
            var watcher = Assert.Single(disk.Watches.All);
            watcher.Signal(files.Root);
            watcher.Signal(first);
            watcher.Signal(deep);
            watcher.Signal(leaf);
        };
        using (var initial = disk.Open())
        {
            Assert.Equal(63, (await initial.GetAsync(files.Root)).Bytes);
            Assert.True(initial.LastReuse!.Saved);
            Assert.Equal(2, files.LengthCount(leaf));
            Assert.Equal(1, files.LengthCount(other));
        }
        using var again = disk.Open();
        Assert.Equal(63, (await again.GetAsync(files.Root)).Bytes);
        Assert.Equal(0, again.LastReuse!.EnumeratedFolders);
        Assert.Equal(0, again.LastReuse.LengthReads);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public async Task One_notified_name_updates_both_hard_links_in_memory_and_on_disk(bool separate, bool linkFlag)
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var first = files.Folder(files.Root, "left");
        var second = separate ? files.Folder(files.Root, "right") : first;
        var original = files.File(first, "a", 10);
        var alias = files.File(second, "b", 10);
        disk.Link(original, alias, linkFlag);
        using (var active = disk.Open())
        {
            Assert.Equal(20, (await active.GetAsync(files.Root)).Bytes);
            files.Nodes[original].Length = 20;
            Assert.Single(disk.Watches.All).Signal(original);
            Assert.Equal(40, (await active.GetAsync(files.Root)).Bytes);
            Assert.True(active.LastReuse!.Saved);
            Assert.Equal(2, files.LengthCount(alias));
        }
        using var next = disk.Open();
        Assert.Equal(40, (await next.GetLargestAsync(files.Root)).Total.Bytes);
        Assert.Equal(0, next.LastReuse!.EnumeratedFolders);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public async Task Last_alias_notification_rechecks_both_names_without_a_disk_snapshot(
        bool separate, bool refuseWrites)
    {
        using var disk = new DiskFixture { RefuseWrites = refuseWrites };
        var files = disk.Files;
        var first = files.Folder(files.Root, "left");
        var second = separate ? files.Folder(files.Root, "right") : first;
        var a = files.File(first, "a", 10);
        var b = files.File(second, "b", 10);
        disk.Link(a, b, linkFlag: true);
        var sibling = files.Folder(files.Root, "unchanged");
        files.File(sibling, "empty", 0);

        using var active = disk.Open();
        Assert.Equal(20, (await active.GetAsync(files.Root)).Bytes);
        Assert.Equal(!refuseWrites, active.LastReuse!.Saved);
        if (!refuseWrites) File.Delete(Assert.Single(Directory.GetFiles(disk.DirectoryPath, "*.bin")));
        files.Nodes[b].Length = 20;
        Assert.Single(disk.Watches.All).Signal(b);
        var updated = await active.GetAsync(files.Root);
        Assert.Equal(ExplorerSizeStatus.Complete, updated.Status);
        Assert.Equal(40, updated.Bytes);
        Assert.Equal(2, files.LengthCount(a));
        Assert.Equal(2, files.LengthCount(b));
        Assert.Equal(1, files.EnumerationCount(sibling));
    }

    [Fact]
    public async Task First_live_edit_after_restart_skips_unchanged_grandchildren()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var parent = files.Folder(files.Root, "one");
        var dirs = Enumerable.Range(0, 100).Select(i => files.Folder(parent, $"child-{i}")).ToArray();
        var leaves = dirs.Select(folder => files.File(folder, "leaf", 1)).ToArray();
        using (var initial = disk.Open()) Assert.Equal(100, (await initial.GetAsync(files.Root)).Bytes);
        using var live = disk.Open();
        Assert.Equal(100, (await live.GetAsync(files.Root)).Bytes);
        Assert.Equal(0, live.LastReuse!.EnumeratedFolders);
        files.Nodes[leaves[12]].Length = 91;
        disk.Change(leaves[12]);
        disk.Watches.All[^1].Signal(leaves[12]);
        Assert.Equal(190, (await live.GetAsync(files.Root)).Bytes);
        Assert.Equal(101, dirs.Sum(files.EnumerationCount));
        Assert.Equal(101, leaves.Sum(files.LengthCount));
        Assert.True(live.LastReuse!.Saved);
    }

    [Fact]
    public async Task Damaged_cache_and_refused_protection_cannot_break_folder_sizes()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var data = files.File(files.Root, "item", 31);
        using (var first = disk.Open()) Assert.Equal(31, (await first.GetAsync(files.Root)).Bytes);
        var path = Assert.Single(Directory.GetFiles(disk.DirectoryPath, "*.bin"));
        File.WriteAllBytes(path, [1, 2, 3]);
        files.Nodes[data].Length = 52;
        disk.RefuseWrites = true;
        using var fresh = disk.Open();
        Assert.Equal(52, (await fresh.GetAsync(files.Root)).Bytes);
        Assert.Equal("Cold", fresh.LastReuse!.Mode);
        Assert.False(fresh.LastReuse.Saved);
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(path));
        Assert.Empty(Directory.GetFiles(disk.DirectoryPath, "*.tmp"));
    }

    [Fact]
    public async Task Cache_ancestors_and_partial_snapshots_are_not_published_as_reusable_results()
    {
        using var disk = new DiskFixture();
        var files = disk.Files;
        var file = files.File(files.Root, "item", 5);
        using (var overlapping = disk.Open(Path.Combine(files.Root, "Cache")))
        {
            Assert.Equal(5, (await overlapping.GetAsync(files.Root)).Bytes);
            Assert.False(overlapping.LastReuse!.Saved);
        }
        files.Nodes[file].Attributes |= FileAttributes.ReparsePoint;
        using var partial = disk.Open();
        Assert.Equal(ExplorerSizeStatus.Partial, (await partial.GetAsync(files.Root)).Status);
        Assert.False(partial.LastReuse!.Saved);
        Assert.False(Directory.Exists(disk.DirectoryPath));
    }

    private sealed class DiskFixture : IExplorerSizePlatform, IDisposable
    {
        public readonly FakeFiles Files = new();
        public readonly FakeWatches Watches = new();
        public readonly string DirectoryPath = Path.Combine(Path.GetTempPath(), "size-restart-" + Guid.NewGuid().ToString("N"));
        private readonly Dictionary<string, ulong> _ids = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<ulong> _linked = [];
        private readonly List<ExplorerSizeChange> _changes = [];
        private ulong _lastId;
        public ulong Journal = 11;
        public long First = 1;
        public bool Available = true;
        public bool Lost, RefuseWrites;

        public ExplorerFolderSizeService Open(string? directory = null) =>
            new(Files, observe: Watches.Open, platform: this, cacheDirectory: directory ?? DirectoryPath);
        private ulong Id(string path) => _ids.TryGetValue(path, out var id) ? id : _ids[path] = ++_lastId;
        public void ReplaceId(string path) => _ids[path] = ++_lastId;
        public void ClearId(string path) => _ids[path] = 0;
        public void MoveId(string old, string current) => _ids[current] = Id(old);
        public void Link(string file, string alias, bool linkFlag)
        {
            Files.Nodes[alias] = Files.Nodes[file];
            _ids[alias] = Id(file);
            if (linkFlag) _linked.Add(Id(file));
        }
        public void Change(string path, string? parent = null, bool dataOnly = false) =>
            _changes.Add(new(Id(path), Id(parent ?? Path.GetDirectoryName(path)!), dataOnly));
        public ExplorerSizeIdentity? Identify(string path, bool directory) =>
            new(7, Id(path), directory ? 0 : Files.ReadLength(path), _linked.Contains(Id(path)));
        public ExplorerSizeCursor? Query(string root) =>
            Available ? new ExplorerSizeCursor(Journal, _changes.Count + 1, First) : null;
        public IReadOnlyList<ExplorerSizeChange>? ReadChanges(string root, ExplorerSizeCursor previous,
            ExplorerSizeCursor current, CancellationToken cancellation) => Lost ? null :
            _changes.Skip((int)previous.Next - 1).ToList();
        public byte[]? Protect(byte[] data) => RefuseWrites ? null : data;
        public byte[]? Unprotect(byte[] data) => data;
        public void Dispose()
        {
            if (Directory.Exists(DirectoryPath)) Directory.Delete(DirectoryPath, recursive: true);
        }
    }
}
