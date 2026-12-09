using System.Collections.Concurrent;
using KOTU.Core.Routing;
using Xunit;

namespace KOTU.Core.Tests;

public class ExplorerFolderSizeTests
{
    [Fact]
    public async Task Real_metadata_sum_includes_hidden_system_and_unknown_extensions()
    {
        var root = Path.Combine(Path.GetTempPath(), "kotu-folder-size-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "nested", "deep"));
        Directory.CreateDirectory(Path.Combine(root, "empty"));
        try
        {
            File.WriteAllBytes(Path.Combine(root, "ordinary.xyz"), new byte[13]);
            var hidden = Path.Combine(root, "hidden.unknown-format");
            File.WriteAllBytes(hidden, new byte[17]);
            File.SetAttributes(hidden, FileAttributes.Hidden | FileAttributes.System);
            File.WriteAllBytes(Path.Combine(root, "nested", "deep", "data.bin"), new byte[101]);
            using var sizes = new ExplorerFolderSizeService();
            var ranking = await sizes.GetLargestAsync(root);
            Assert.Equal(131, ranking.Total.Bytes);
            Assert.Equal(ExplorerSizeStatus.Complete, ranking.Total.Status);
            Assert.Equal(0, ranking.Total.Issues.Total);
            Assert.Equal(new[] { "nested", "hidden.unknown-format", "ordinary.xyz", "empty" },
                ranking.Items.Select(item => item.Name));
            Assert.Equal(101, ranking.Items[0].Size.Bytes);
            Assert.True(ranking.Items[0].IsFolder);
            Assert.Equal(0, ranking.Items[^1].Size.Bytes);
            Assert.Equal(ExplorerSizeStatus.Complete, ranking.Items[^1].Size.Status);
            Assert.True(sizes.TryGetCached(Path.Combine(root, "nested"), out var nested));
            Assert.Equal(101, nested!.Bytes);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Ranking_is_mixed_direct_children_and_remains_bounded_beyond_listing_limit()
    {
        var files = new FakeFiles();
        for (var i = 0; i < 10_020; ++i) files.File(files.Root, $"item-{i:D5}.unlisted", i);
        var folder = files.Folder(files.Root, "folder");
        files.File(folder, "not-a-direct-child.bin", 30_000);
        using var sizes = new ExplorerFolderSizeService(files);
        var ranking = await sizes.GetLargestAsync(files.Root);
        Assert.Equal(10_020L * 10_019 / 2 + 30_000, ranking.Total.Bytes);
        Assert.Equal(10, ranking.Items.Count);
        Assert.Equal("folder", ranking.Items[0].Name);
        Assert.Equal("item-10019.unlisted", ranking.Items[1].Name);
        Assert.DoesNotContain(ranking.Items, item => item.Name == "not-a-direct-child.bin");
        Assert.Equal(ExplorerSizeStatus.Complete, ranking.Total.Status);
        Assert.Equal(3, (await sizes.GetLargestAsync(files.Root, 3)).Items.Count);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => sizes.GetLargestAsync(files.Root, 0));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => sizes.GetLargestAsync(files.Root, 11));
        Assert.Equal(1, files.EnumerationCount(files.Root));
    }

    [Fact]
    public async Task Empty_missing_denied_and_partial_results_are_distinct()
    {
        var files = new FakeFiles();
        var empty = files.Folder(files.Root, "empty");
        var denied = files.Folder(files.Root, "denied");
        files.Nodes[denied].EnumerationError = new UnauthorizedAccessException();
        var gone = files.File(files.Root, "gone", 19);
        files.Nodes[gone].ReadError = new FileNotFoundException();
        files.File(files.Root, "readable", 7);
        using var sizes = new ExplorerFolderSizeService(files);
        var zero = await sizes.GetAsync(empty);
        Assert.Equal(0, zero.Bytes);
        Assert.Equal(ExplorerSizeStatus.Complete, zero.Status);
        var noAccess = await sizes.GetAsync(denied);
        Assert.Equal(ExplorerSizeStatus.Unavailable, noAccess.Status);
        Assert.Equal(1, noAccess.Issues.AccessDenied);
        var missing = await sizes.GetAsync(Path.Combine(files.Root, "absent"));
        Assert.Equal(ExplorerSizeStatus.Unavailable, missing.Status);
        Assert.Equal(1, missing.Issues.Missing);
        var ranking = await sizes.GetLargestAsync(files.Root);
        Assert.Equal(7, ranking.Total.Bytes);
        Assert.Equal(ExplorerSizeStatus.Partial, ranking.Total.Status);
        Assert.Equal(1, ranking.Total.Issues.AccessDenied);
        Assert.Equal(1, ranking.Total.Issues.Missing);
        Assert.Equal(new[] { "readable", "empty" }, ranking.Items.Select(item => item.Name));
    }

    [Fact]
    public async Task Enumeration_failure_after_a_child_retains_partial_bytes_and_reason()
    {
        var files = new FakeFiles();
        files.File(files.Root, "first", 41);
        files.File(files.Root, "unseen", 80);
        files.Nodes[files.Root].EnumerationError = new IOException();
        files.Nodes[files.Root].FailAfter = 1;
        using var sizes = new ExplorerFolderSizeService(files);
        var result = await sizes.GetLargestAsync(files.Root);
        Assert.Equal(41, result.Total.Bytes);
        Assert.Equal(ExplorerSizeStatus.Partial, result.Total.Status);
        Assert.Equal(1, result.Total.Issues.MetadataUnavailable);
        Assert.Equal("first", Assert.Single(result.Items).Name);
    }

    [Theory]
    [InlineData((int)FileAttributes.ReparsePoint, false)]
    [InlineData((int)FileAttributes.ReparsePoint, true)]
    [InlineData((int)FileAttributes.Offline, false)]
    [InlineData(0x40000, true)]
    [InlineData(0x400000, true)]
    [InlineData(0, false)]
    public async Task Unsafe_listed_or_current_attributes_never_enter_or_read_length(int flag, bool folder)
    {
        var files = new FakeFiles();
        var path = folder ? files.Folder(files.Root, "unsafe") : files.File(files.Root, "unsafe", 50);
        var unsafeAttributes = flag == 0 ? 0 : (FileAttributes)flag | (folder ? FileAttributes.Directory : FileAttributes.Normal);
        files.ListedAttributes[path] = unsafeAttributes;
        // 현재 속성이 로컬이어도 열거 때의 recall/reparse/unknown 보호를 낮추지 않는다.
        using var sizes = new ExplorerFolderSizeService(files);
        var listed = await sizes.GetLargestAsync(files.Root);
        Assert.Equal(ExplorerSizeStatus.Partial, listed.Total.Status);
        Assert.Equal(1, listed.Total.Issues.Total);
        Assert.Empty(listed.Items);
        Assert.Equal(0, files.EnumerationCount(path));
        Assert.Equal(0, files.LengthCount(path));
        sizes.Invalidate();
        files.ListedAttributes.Clear();
        files.Nodes[path].Attributes = unsafeAttributes;
        var current = await sizes.GetAsync(path);
        Assert.Equal(ExplorerSizeStatus.Unavailable, current.Status);
        Assert.Equal(1, current.Issues.Total);
        Assert.Equal(0, files.EnumerationCount(path));
        Assert.Equal(0, files.LengthCount(path));
    }

    [Fact]
    public async Task Replacement_or_delete_during_length_read_is_not_presented_as_a_complete_size()
    {
        var files = new FakeFiles();
        var replaced = files.File(files.Root, "replaced", 20);
        var deleted = files.File(files.Root, "deleted", 80);
        files.BeforeLength = path =>
        {
            if (path == replaced) files.Nodes[path].Attributes = FileAttributes.Directory;
            if (path == deleted) files.Nodes[path].ReadError = new FileNotFoundException();
        };
        using var sizes = new ExplorerFolderSizeService(files);
        var result = await sizes.GetLargestAsync(files.Root);
        Assert.Equal(0, result.Total.Bytes);
        Assert.Equal(ExplorerSizeStatus.Partial, result.Total.Status);
        Assert.Equal(1, result.Total.Issues.Changed);
        Assert.Equal(1, result.Total.Issues.Missing);
        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task Overflow_is_saturated_and_explicitly_partial()
    {
        var files = new FakeFiles();
        files.File(files.Root, "large", long.MaxValue);
        files.File(files.Root, "one-more", 1);
        using var sizes = new ExplorerFolderSizeService(files);
        var size = await sizes.GetAsync(files.Root);
        Assert.Equal(long.MaxValue, size.Bytes);
        Assert.Equal(ExplorerSizeStatus.Partial, size.Status);
        Assert.Equal(1, size.Issues.Overflow);
    }

    [Fact]
    public async Task Deep_tree_uses_iterative_traversal_and_cache_is_bounded()
    {
        var files = new FakeFiles();
        var parent = files.Root;
        for (var i = 0; i < 2_000; ++i)
        {
            // 가짜 FS 경로 길이와 호출 스택 깊이는 분리해서 반복 순회 자체를 검증한다.
            var child = Path.Combine(files.Root, "level-" + i);
            files.Add(child, FileAttributes.Directory);
            files.Nodes[parent].Children.Add(child);
            parent = child;
        }
        files.File(parent, "leaf", 89);
        using var sizes = new ExplorerFolderSizeService(files, 3);
        Assert.Equal(89, (await sizes.GetAsync(files.Root)).Bytes);
        Assert.False(sizes.TryGetCached(parent, out _));
        Assert.True(sizes.TryGetCached(files.Root, out _));
        Assert.True(sizes.TryGetCached(Path.Combine(files.Root, "level-0"), out _));
    }

    [Fact]
    public async Task Same_path_list_and_ranking_share_work_and_one_consumer_cannot_cancel_another()
    {
        var files = new FakeFiles();
        files.File(files.Root, "data", 47);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        files.BeforeEnumerate = _ => { entered.Set(); Assert.True(release.Wait(TimeSpan.FromSeconds(10))); };
        using var sizes = new ExplorerFolderSizeService(files);
        using var rowCancellation = new CancellationTokenSource();
        var row = sizes.GetAsync(files.Root, rowCancellation.Token);
        Assert.True(entered.Wait(TimeSpan.FromSeconds(10)));
        var rank = sizes.GetLargestAsync(files.Root);
        rowCancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => row);
        Assert.False(rank.IsCompleted);
        release.Set();
        Assert.Equal(47, (await rank).Total.Bytes);
        Assert.Equal(1, files.EnumerationCount(files.Root));
        Assert.Equal(47, (await sizes.GetAsync(files.Root)).Bytes);
        Assert.Equal(1, files.EnumerationCount(files.Root));
    }

    [Fact]
    public async Task Parent_scan_populates_a_queued_child_without_duplicate_enumeration()
    {
        var files = new FakeFiles();
        var child = files.Folder(files.Root, "child");
        files.File(child, "data", 17);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        files.BeforeEnumerate = path =>
        {
            if (path == child) { entered.Set(); Assert.True(release.Wait(TimeSpan.FromSeconds(10))); }
        };
        using var sizes = new ExplorerFolderSizeService(files);
        var rank = sizes.GetLargestAsync(files.Root);
        Assert.True(entered.Wait(TimeSpan.FromSeconds(10)));
        var row = sizes.GetAsync(child);
        release.Set();
        Assert.Equal(17, (await rank).Total.Bytes);
        Assert.Equal(17, (await row).Bytes);
        Assert.Equal(1, files.EnumerationCount(child));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Last_consumer_cancellation_or_invalidation_rejects_late_result_and_allows_replacement(bool invalidate)
    {
        var files = new FakeFiles();
        files.File(files.Root, "data", 23);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        files.BeforeEnumerate = _ => { entered.Set(); Assert.True(release.Wait(TimeSpan.FromSeconds(10))); };
        using var sizes = new ExplorerFolderSizeService(files);
        using var cancellation = new CancellationTokenSource();
        var old = sizes.GetAsync(files.Root, cancellation.Token);
        Assert.True(entered.Wait(TimeSpan.FromSeconds(10)));
        var revision = sizes.Revision;
        if (invalidate) sizes.Invalidate(); else cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => old);
        Assert.False(sizes.TryGetCached(files.Root, out _));
        if (invalidate) Assert.True(sizes.Revision > revision);
        var replacement = sizes.GetLargestAsync(files.Root);
        release.Set();
        Assert.Equal(23, (await replacement).Total.Bytes);
        Assert.Equal(2, files.EnumerationCount(files.Root));
    }

    [Fact]
    public async Task Queued_cancellation_and_dispose_finish_consumers_without_waiting_for_io()
    {
        var files = new FakeFiles();
        var other = files.Folder(files.Root, "other");
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var exited = new ManualResetEventSlim();
        files.BeforeEnumerate = path =>
        {
            if (path != files.Root) return;
            entered.Set();
            Assert.True(release.Wait(TimeSpan.FromSeconds(10)));
            exited.Set();
        };
        using var sizes = new ExplorerFolderSizeService(files);
        var running = sizes.GetAsync(files.Root);
        Assert.True(entered.Wait(TimeSpan.FromSeconds(10)));
        using var cancellation = new CancellationTokenSource();
        var queued = sizes.GetAsync(other, cancellation.Token);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queued);
        sizes.Dispose();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sizes.GetAsync(files.Root));
        Assert.False(sizes.TryGetCached(files.Root, out _));
        Assert.Equal(0, files.EnumerationCount(other));
        release.Set();
        Assert.True(exited.Wait(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task Cache_is_snapshot_until_refresh_and_changed_only_runs_on_invalidation_caller()
    {
        var files = new FakeFiles();
        var file = files.File(files.Root, "data", 31);
        using var sizes = new ExplorerFolderSizeService(files);
        var eventThreads = new List<int>();
        sizes.Changed += () => eventThreads.Add(Environment.CurrentManagedThreadId);
        var first = await sizes.GetAsync(files.Root);
        files.Nodes[file].Length = 59;
        Assert.Same(first, await sizes.GetAsync(files.Root));
        Assert.Empty(eventThreads);
        var caller = Environment.CurrentManagedThreadId;
        sizes.Invalidate();
        Assert.Equal(caller, Assert.Single(eventThreads));
        var next = await sizes.GetAsync(files.Root);
        Assert.Equal(59, next.Bytes);
        Assert.True(first.StartedUtc <= first.CompletedUtc);
        Assert.True(next.CompletedUtc >= first.CompletedUtc);
        Assert.Single(eventThreads);
    }

    [Fact]
    public async Task Session_navigation_rescan_refresh_and_dispose_invalidate_sizes()
    {
        var root = Path.Combine(Path.GetTempPath(), "kotu-size-session-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var deep = Directory.CreateDirectory(Path.Combine(root, "child", "deep")).FullName;
            var path = Path.Combine(deep, "file");
            File.WriteAllBytes(path, new byte[3]);
            using var session = new ExplorerSession();
            session.BeginNavigation(root);
            session.AcceptScan([]);
            session.MarkDisplayed();
            Assert.Equal(3, (await session.FolderSizes.GetAsync(root)).Bytes);
            File.WriteAllBytes(path, new byte[7]);
            session.InvalidateDetailsForRefresh(Path.Combine(root, "stale"));
            Assert.True(session.FolderSizes.TryGetCached(root, out _));
            session.InvalidateDetailsForRefresh(root);
            Assert.False(session.FolderSizes.TryGetCached(root, out _));
            Assert.Equal(7, (await session.FolderSizes.GetAsync(root)).Bytes);
            session.AcceptScan([]);
            Assert.False(session.FolderSizes.TryGetCached(root, out _));
            await session.FolderSizes.GetAsync(root);
            session.BeginNavigation(deep);
            Assert.False(session.FolderSizes.TryGetCached(root, out _));
            session.Dispose();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => session.FolderSizes.GetAsync(root));
        }
        finally { Directory.Delete(root, true); }
    }

    private sealed class FakeFiles : IExplorerSizeFileSystem
    {
        internal sealed class Node(FileAttributes attributes)
        {
            public FileAttributes Attributes = attributes;
            public long Length;
            public readonly List<string> Children = [];
            public Exception? ReadError;
            public Exception? EnumerationError;
            public int FailAfter;
        }

        public string Root { get; } = Path.Combine(Path.GetTempPath(), "kotu-size-fake-" + Guid.NewGuid().ToString("N"));
        public readonly Dictionary<string, Node> Nodes = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, FileAttributes> ListedAttributes = new(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, int> _enumerations = new(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, int> _lengths = new(StringComparer.OrdinalIgnoreCase);
        public Action<string>? BeforeEnumerate;
        public Action<string>? BeforeLength;
        public FakeFiles() => Add(Root, FileAttributes.Directory);
        public void Add(string path, FileAttributes attributes) => Nodes.Add(path, new(attributes));
        public string Folder(string parent, string name)
        {
            var path = Path.Combine(parent, name);
            Add(path, FileAttributes.Directory);
            Nodes[parent].Children.Add(path);
            return path;
        }
        public string File(string parent, string name, long length)
        {
            var path = Path.Combine(parent, name);
            Add(path, FileAttributes.Normal);
            Nodes[path].Length = length;
            Nodes[parent].Children.Add(path);
            return path;
        }
        public int EnumerationCount(string path) => _enumerations.GetValueOrDefault(path);
        public int LengthCount(string path) => _lengths.GetValueOrDefault(path);
        public FileAttributes ReadAttributes(string path)
        {
            if (!Nodes.TryGetValue(path, out var node)) throw new FileNotFoundException();
            if (node.ReadError is { } error) throw error;
            return node.Attributes;
        }
        public long ReadLength(string path)
        {
            _lengths.AddOrUpdate(path, 1, (_, count) => count + 1);
            BeforeLength?.Invoke(path);
            return Nodes[path].Length;
        }
        public IEnumerable<ExplorerSizeEntry> Enumerate(string folder)
        {
            _enumerations.AddOrUpdate(folder, 1, (_, count) => count + 1);
            BeforeEnumerate?.Invoke(folder);
            var node = Nodes[folder];
            for (var i = 0; i <= node.Children.Count; ++i)
            {
                if (node.EnumerationError is { } error && i == node.FailAfter) throw error;
                if (i == node.Children.Count) yield break;
                var path = node.Children[i];
                yield return new(path, ListedAttributes.GetValueOrDefault(path, Nodes[path].Attributes));
            }
        }
    }
}
