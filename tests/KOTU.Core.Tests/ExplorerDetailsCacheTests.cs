using KOTU.Core.Content;
using KOTU.Core.Contracts;
using KOTU.Core.Routing;
using KOTU.Core.Threading;
using Xunit;

namespace KOTU.Core.Tests;

public class ExplorerDetailsCacheTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "kotu-details-" + Guid.NewGuid().ToString("N"));
    public ExplorerDetailsCacheTests() => Directory.CreateDirectory(_folder);
    public void Dispose() => Directory.Delete(_folder, true);

    private ExplorerListing.Entry FileEntry(string name = "file.txt", string contents = "saved")
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, contents);
        return Snapshot(path);
    }

    private static ExplorerListing.Entry Snapshot(string path)
    {
        var file = new FileInfo(path);
        return new(path, file.Name, false, file.Length, file.LastWriteTime, file.CreationTime, false, file.Attributes);
    }

    [Fact]
    public async Task Snapshot_guards_and_missing_files_never_read_content()
    {
        using var cache = new ExplorerDetailsCache();
        var entry = FileEntry();
        var reads = 0;
        ExplorerDetails? Read(string _, CancellationToken __) { reads++; return ExplorerDetails.Lines(3); }
        Assert.Null(await cache.GetAsync(entry with { IsPlaceholder = true }, Read, default));
        Assert.Null(await cache.GetAsync(entry with { Attributes = 0 }, Read, default));
        Assert.Null(await cache.GetAsync(entry with { IsFolder = true }, Read, default));
        File.Delete(entry.Path);
        Assert.Null(await cache.GetAsync(entry, Read, default));
        Assert.Equal(0, reads);
    }

    [Fact]
    public async Task Completed_values_reuse_but_changes_and_invalidation_recompute()
    {
        using var cache = new ExplorerDetailsCache();
        var entry = FileEntry();
        var reads = 0;
        ExplorerDetails? Read(string _, CancellationToken __) => ExplorerDetails.Lines(++reads);
        Assert.Equal("1 line", (await cache.GetAsync(entry, Read, default))?.Text);
        Assert.Equal("1 line", (await cache.GetAsync(entry, Read, default))?.Text);
        cache.Invalidate([entry.Path]);
        Assert.Equal("2 lines", (await cache.GetAsync(entry, Read, default))?.Text);
        File.AppendAllText(entry.Path, "more");
        Assert.Null(await cache.GetAsync(entry, Read, default));
        Assert.Equal("3 lines", (await cache.GetAsync(Snapshot(entry.Path), Read, default))?.Text);
    }

    [Fact]
    public async Task Replacement_during_read_cannot_cache_result()
    {
        using var cache = new ExplorerDetailsCache();
        var entry = FileEntry();
        Assert.Null(await cache.GetAsync(entry, (path, _) =>
        {
            File.AppendAllText(path, "changed");
            return ExplorerDetails.Lines(99);
        }, default));
        Assert.Equal("1 line", (await cache.GetAsync(Snapshot(entry.Path), (_, _) => ExplorerDetails.Lines(1), default))?.Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cancellation_or_invalidation_during_read_rejects_late_result(bool invalidate)
    {
        using var cache = new ExplorerDetailsCache();
        using var cancellation = new CancellationTokenSource();
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var entry = FileEntry();
        var pending = cache.GetAsync(entry, (_, _) =>
        {
            entered.Set();
            Assert.True(release.Wait(TimeSpan.FromSeconds(10)));
            return ExplorerDetails.Lines(99);
        }, cancellation.Token);
        Assert.True(entered.Wait(TimeSpan.FromSeconds(10)));
        if (invalidate) cache.Invalidate([entry.Path]); else cancellation.Cancel();
        release.Set();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Equal("1 line", (await cache.GetAsync(entry, (_, _) => ExplorerDetails.Lines(1), default))?.Text);
    }

    [Fact]
    public async Task Archives_only_reuse_opened_numbers_in_same_window_and_same_identity()
    {
        using var cache = new ExplorerDetailsCache();
        using var other = new ExplorerDetailsCache();
        var entry = FileEntry("a.7z");
        ExplorerDetails? NoBackend(string _, CancellationToken __) => throw new Exception("No automatic archive backend");
        Assert.Null(await cache.GetAsync(entry, NoBackend, default));
        var identity = ExplorerFileIdentity.ReadLocal(entry.Path, false, default)!;
        cache.RememberArchive(new(entry.Path, identity, 2));
        Assert.Equal("250%", (await cache.GetAsync(entry, NoBackend, default))?.Text);
        Assert.Null(await other.GetAsync(entry, NoBackend, default));
        cache.Invalidate([entry.Path]);
        Assert.Null(await cache.GetAsync(entry, NoBackend, default));
        cache.RememberArchive(new(entry.Path, identity, 2));
        File.AppendAllText(entry.Path, "new");
        Assert.Null(await cache.GetAsync(Snapshot(entry.Path), NoBackend, default));
        Assert.Null(ExplorerDetails.Compression(2, 0));
        Assert.Null(ExplorerDetails.Compression(0, 2));
    }

    [Fact]
    public async Task Lru_bound_and_disposal_release_window_results()
    {
        using var cache = new ExplorerDetailsCache(2);
        var entries = new[] { FileEntry("1.txt"), FileEntry("2.txt"), FileEntry("3.txt") };
        var reads = 0;
        ExplorerDetails? Read(string _, CancellationToken __) => ExplorerDetails.Lines(++reads);
        foreach (var entry in entries) await cache.GetAsync(entry, Read, default);
        Assert.Equal("4 lines", (await cache.GetAsync(entries[0], Read, default))?.Text);
        cache.Dispose();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cache.GetAsync(entries[0], Read, default));
        Assert.Equal(4, reads);
    }

    [Fact]
    public void Nested_archive_contract_rejects_old_attachment_and_carries_only_numbers()
    {
        var queue = new Queue<Action>();
        var child = new ArchiveSource();
        var host = new ChildContentHost(queue.Enqueue);
        using var shell = new ContentContractSession(host, queue.Enqueue, () => true);
        var received = new List<OpenedArchiveDetails>();
        shell.ArchiveDetailsAvailable += received.Add;
        host.Attach(child, "old");
        var value = new OpenedArchiveDetails("old", new(8, DateTime.UnixEpoch, DateTime.UnixEpoch, FileAttributes.Normal), 10);
        child.Raise(value);
        host.Detach(() => { });
        host.Attach(child, "new");
        child.Raise(value with { Path = "new" });
        while (queue.TryDequeue(out var action)) action();
        Assert.Equal("new", Assert.Single(received).Path);
        host.Detach(() => { });
    }

    [Fact]
    public async Task Dedicated_workers_never_exceed_two_and_queued_cancellation_does_not_fetch()
    {
        using var cache = new ExplorerDetailsCache();
        using var release = new ManualResetEventSlim();
        using var started = new CountdownEvent(2);
        using var cancellation = new CancellationTokenSource();
        var entries = Enumerable.Range(0, 8).Select(i => FileEntry(i + ".txt")).ToArray();
        var reads = 0;
        var pending = entries.Select(entry => cache.GetAsync(entry, (_, _) =>
        {
            Interlocked.Increment(ref reads);
            started.Signal();
            Assert.True(release.Wait(TimeSpan.FromSeconds(10)));
            return ExplorerDetails.Lines(1);
        }, cancellation.Token)).ToArray();
        Assert.True(started.Wait(TimeSpan.FromSeconds(10)));
        Assert.Equal(2, Volatile.Read(ref reads));
        cancellation.Cancel();
        release.Set();
        foreach (var task in pending) await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.Equal(2, reads);
    }

    [Fact]
    public async Task Cloud_snapshot_discards_previous_opened_archive_value()
    {
        using var cache = new ExplorerDetailsCache();
        var entry = FileEntry("cloud.rar");
        cache.RememberArchive(new(entry.Path, ExplorerFileIdentity.ReadLocal(entry.Path, false, default)!, 10));
        Assert.Null(await cache.GetAsync(entry with { IsPlaceholder = true }, (_, _) => throw new Exception(), default));
        Assert.Null(await cache.GetAsync(entry, (_, _) => throw new Exception(), default));
    }

    [Theory]
    [InlineData(".7z")]
    [InlineData(".rar")]
    public async Task Same_folder_return_keeps_opened_archive_but_explicit_refresh_discards_it(string extension)
    {
        var entry = FileEntry("return" + extension);
        using var session = new ExplorerSession();
        session.Start(new DetailsSessionServices(() => [Snapshot(entry.Path)]));
        Assert.True(await session.NavigateAsync(_folder, ExplorerListing.AllFiles));
        var first = Assert.Single(session.Entries);
        session.Details.RememberArchive(new(entry.Path, ExplorerFileIdentity.ReadLocal(entry.Path, false, default)!, 2));
        var revision = session.Details.Revision;
        ExplorerDetails? NoBackend(string _, CancellationToken __) => throw new Exception("No automatic archive backend");

        // 콘텐츠를 닫고 S1로 돌아오는 경로는 같은 폴더를 새 Entry 객체로 다시 스캔한다.
        Assert.True(await session.NavigateAsync(_folder, ExplorerListing.AllFiles));
        Assert.NotSame(first, Assert.Single(session.Entries));
        Assert.Equal(revision, session.Details.Revision);
        Assert.Equal("250%", (await session.Details.GetAsync(session.Entries[0], NoBackend, default))?.Text);
        session.InvalidateDetailsForRefresh(Path.Combine(_folder, "stale-surface"));
        Assert.Equal(revision, session.Details.Revision);

        session.InvalidateDetailsForRefresh(_folder);
        Assert.True(session.Details.Revision > revision);
        Assert.True(await session.NavigateAsync(_folder, ExplorerListing.AllFiles));
        Assert.Null(await session.Details.GetAsync(session.Entries[0], NoBackend, default));
    }

    [Theory]
    [InlineData("size")]
    [InlineData("modified")]
    [InlineData("created")]
    [InlineData("cloud")]
    [InlineData("attributes")]
    [InlineData("deleted")]
    [InlineData("renamed")]
    public async Task Rescan_file_changes_discard_opened_archive_even_if_original_snapshot_returns(string change)
    {
        var entry = FileEntry("changed.7z");
        using var session = new ExplorerSession();
        session.BeginNavigation(_folder);
        session.AcceptScan([entry]);
        session.Details.RememberArchive(new(entry.Path, ExplorerFileIdentity.ReadLocal(entry.Path, false, default)!, 2));
        var changed = change switch
        {
            "size" => entry with { Size = entry.Size + 1 },
            "modified" => entry with { Modified = entry.Modified.AddSeconds(1) },
            "created" => entry with { Created = entry.Created.AddSeconds(1) },
            "cloud" => entry with { IsPlaceholder = true },
            "attributes" => entry with { Attributes = entry.Attributes | FileAttributes.ReadOnly },
            "renamed" => entry with { Path = entry.Path + ".renamed" },
            _ => entry,
        };
        var revision = session.Details.Revision;
        session.AcceptScan(change == "deleted" ? [] : [changed]);
        Assert.True(session.Details.Revision > revision);
        session.AcceptScan([entry with { }]);
        Assert.Null(await session.Details.GetAsync(entry, (_, _) => throw new Exception("No automatic archive backend"), default));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Watch_changes_discard_opened_archive_when_metadata_is_unchanged(bool error)
    {
        var entry = FileEntry("watched.rar");
        var services = new DetailsSessionServices(() => [Snapshot(entry.Path)]);
        using var session = new ExplorerSession();
        session.Start(services);
        Assert.True(await session.NavigateAsync(_folder, ExplorerListing.AllFiles));
        session.Details.RememberArchive(new(entry.Path, ExplorerFileIdentity.ReadLocal(entry.Path, false, default)!, 2));
        var revision = session.Details.Revision;
        var changes = new WatchChanges();
        if (error) changes.MarkError(); else changes.Add(entry.Path);
        services.Watch!.Fire(changes);
        Assert.True(session.Details.Revision > revision);
        Assert.Null(await session.Details.GetAsync(session.Entries[0], (_, _) => throw new Exception("No automatic archive backend"), default));
    }

    private sealed class DetailsSessionServices(Func<IReadOnlyList<ExplorerListing.Entry>> scan) : IExplorerSessionServices
    {
        public DetailsWatch? Watch { get; private set; }
        public bool IsEditing => false;
        public bool TryEnqueue(Action action) { action(); return true; }
        public Task<IReadOnlyList<ExplorerListing.Entry>> ScanAsync(string folder, IReadOnlyList<string> extensions,
            bool includeHidden, CancellationToken cancellation) => Task.FromResult(scan());
        public Task<string> ExistingAncestorAsync(string folder, CancellationToken cancellation) => Task.FromResult(folder);
        public Task<IExplorerFolderWatch> CreateWatchAsync(string folder, Action<WatchChanges> changed)
        {
            Watch = new(changed);
            return Task.FromResult<IExplorerFolderWatch>(Watch);
        }
        public void Dispose() { }
    }

    private sealed class DetailsWatch(Action<WatchChanges> changed) : IExplorerFolderWatch
    {
        public void Fire(WatchChanges changes) => changed(changes);
        public void RequestRefresh() { }
        public void StopNotifications() { }
        public void Dispose() { }
    }

    private sealed class ArchiveSource : IArchiveDetailsSource
    {
        public event Action<OpenedArchiveDetails>? ArchiveDetailsAvailable;
        internal void Raise(OpenedArchiveDetails value) => ArchiveDetailsAvailable?.Invoke(value);
    }
}
