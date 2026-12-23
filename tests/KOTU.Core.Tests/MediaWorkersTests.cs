using KOTU.Core.Navigation;
using KOTU.Core.Threading;
using Xunit;

namespace KOTU.Core.Tests;

public class MediaWorkersTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private static FolderPlaylist Pair() =>
        FolderPlaylist.FromOrdered(["1.mp3", "2.mp3"], "1.mp3", [".mp3"]);

    [Fact]
    public async Task Early_end_and_replay_share_the_initial_scan_and_its_single_retry()
    {
        using var workers = new MediaWorkers("media test");
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var calls = 0;
        var applied = new List<FolderPlaylist>();
        workers.StartPlaylist(_ =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                started.TrySetResult();
                if (!release.Wait(Limit)) throw new TimeoutException();
                throw new IOException();
            }
            return Pair();
        }, applied.Add);
        await started.Task.WaitAsync(Limit);
        var ended = workers.WaitForPlaylistAsync(default, Limit);
        try
        {
            workers.StartPlaylist(_ => throw new InvalidOperationException(), applied.Add);
            Assert.False(ended.IsCompleted);
            Assert.True(await workers.Playback.Run(_ => true).WaitAsync(Limit));
        }
        finally { release.Set(); }
        await ended.WaitAsync(Limit);
        Assert.Equal("2.mp3", Assert.Single(applied).PeekNext);
        Assert.Equal(2, calls);
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public async Task Repeated_end_events_do_not_restart_a_failed_scan(bool accessDenied, int expected)
    {
        using var workers = new MediaWorkers("media test");
        var calls = 0;
        var applied = false;
        workers.StartPlaylist(_ =>
        {
            Interlocked.Increment(ref calls);
            if (accessDenied) throw new UnauthorizedAccessException();
            throw new InvalidOperationException();
        }, _ => applied = true);
        await workers.WaitForPlaylistAsync(default, Limit);
        await workers.WaitForPlaylistAsync(default, Limit);
        Assert.False(applied);
        Assert.Equal(expected, calls);
    }

    [Theory]
    [InlineData("shell")]
    [InlineData("switch")]
    [InlineData("unload")]
    public async Task Shell_order_switch_and_unload_release_end_wait_without_accepting_stale_results(string action)
    {
        using var workers = new MediaWorkers("media test");
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stale = false;
        workers.StartPlaylist(_ =>
        {
            started.TrySetResult();
            try { return release.Wait(Limit) ? Pair() : throw new TimeoutException(); }
            finally { finished.TrySetResult(); }
        }, _ => stale = true);
        await started.Task.WaitAsync(Limit);
        var ended = workers.WaitForPlaylistAsync(default, Timeout.InfiniteTimeSpan);
        try
        {
            if (action == "unload") workers.Dispose();
            else if (action == "shell") workers.Playlist.Cancel();
            else workers.CancelQueries();
            await ended.WaitAsync(Limit);
            Assert.False(finished.Task.IsCompleted);
        }
        finally { release.Set(); }
        await finished.Task.WaitAsync(Limit);
        if (action == "switch")
        {
            FolderPlaylist? current = null;
            workers.StartPlaylist(_ => Pair(), list => current = list);
            await workers.WaitForPlaylistAsync(default, Limit);
            Assert.NotNull(current);
        }
        Assert.False(stale);
    }

    [Fact]
    public async Task End_timeout_or_user_action_keeps_the_scan_for_manual_navigation()
    {
        using var workers = new MediaWorkers("media test");
        using var release = new ManualResetEventSlim();
        using var request = new CancellationTokenSource();
        FolderPlaylist? current = null;
        workers.StartPlaylist(_ => release.Wait(Limit) ? Pair() : throw new TimeoutException(), list => current = list);
        try
        {
            await workers.WaitForPlaylistAsync(default, TimeSpan.Zero);
            var ended = workers.WaitForPlaylistAsync(request.Token, Timeout.InfiniteTimeSpan);
            request.Cancel();
            await ended.WaitAsync(Limit);
            Assert.Null(current);
        }
        finally { release.Set(); }
        await workers.WaitForPlaylistAsync(default, Limit);
        Assert.Equal("2.mp3", current?.PeekNext);
    }

    [Theory]
    [InlineData(FileAttributes.Normal, AutomaticPlaybackFile.Local)]
    [InlineData(FileAttributes.Directory, AutomaticPlaybackFile.Unavailable)]
    [InlineData(FileAttributes.Offline, AutomaticPlaybackFile.Unavailable)]
    [InlineData((FileAttributes)0x40000, AutomaticPlaybackFile.Unavailable)]
    [InlineData((FileAttributes)0x400000, AutomaticPlaybackFile.Unavailable)]
    [InlineData((FileAttributes)0, AutomaticPlaybackFile.Unavailable)]
    public void Automatic_playback_requires_confirmed_local_file(FileAttributes attributes, AutomaticPlaybackFile expected)
    {
        Assert.Equal(expected, FolderPlaylist.CheckAutomaticPlayback("2.mp3", default, _ => attributes));
    }

    [Fact]
    public void Only_confirmed_missing_candidates_may_be_removed_and_cancelled_probes_cannot_open()
    {
        Assert.Equal(AutomaticPlaybackFile.Missing,
            FolderPlaylist.CheckAutomaticPlayback("2.mp3", default, _ => throw new FileNotFoundException()));
        Assert.Equal(AutomaticPlaybackFile.Unavailable,
            FolderPlaylist.CheckAutomaticPlayback("2.mp3", default, _ => throw new UnauthorizedAccessException()));
        using var stop = new CancellationTokenSource();
        Assert.Throws<OperationCanceledException>(() =>
            FolderPlaylist.CheckAutomaticPlayback("2.mp3", stop.Token, _ => { stop.Cancel(); return FileAttributes.Normal; }));
    }

    [Fact]
    public async Task Blocked_folder_scan_cannot_delay_playback_or_run_obsolete_info()
    {
        using var workers = new MediaWorkers("media test");
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var scan = workers.QueryAsync(_ =>
        {
            started.TrySetResult();
            return release.Wait(Limit);
        }, workers.Playlist.Begin());
        await started.Task.WaitAsync(Limit);
        var obsoleteCalls = 0;
        var old = workers.QueryAsync(_ => Interlocked.Increment(ref obsoleteCalls), workers.Info.Begin());
        var latest = workers.QueryAsync(_ => 42, workers.Info.Begin());
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => old.WaitAsync(Limit));
            var control = await workers.Playback.Run(_ => 7).WaitAsync(Limit);
            Assert.Equal(7, control);
            Assert.False(scan.IsCompleted);
            Assert.False(latest.IsCompleted);
        }
        finally { release.Set(); }
        Assert.True(await scan.WaitAsync(Limit));
        Assert.Equal(42, await latest.WaitAsync(Limit));
        Assert.Equal(0, obsoleteCalls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task File_switch_or_unload_discards_running_info_and_queued_playlist(bool unload)
    {
        using var workers = new MediaWorkers("media test");
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var info = workers.QueryAsync(_ =>
        {
            started.TrySetResult();
            return release.Wait(Limit);
        }, workers.Info.Begin());
        await started.Task.WaitAsync(Limit);
        var calls = 0;
        var list = workers.QueryAsync(_ => Interlocked.Increment(ref calls), workers.Playlist.Begin());
        try
        {
            if (unload) workers.Dispose();
            else workers.CancelQueries();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => list.WaitAsync(Limit));
        }
        finally { release.Set(); }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => info.WaitAsync(Limit));
        Assert.Equal(0, calls);
        if (!unload)
            Assert.True(await workers.QueryAsync(_ => true, workers.Info.Begin()).WaitAsync(Limit));
    }

    [Fact]
    public void Cancelled_scan_stops_before_opening_a_missing_folder()
    {
        var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "sample.mp3");
        Assert.Throws<OperationCanceledException>(() =>
            FolderPlaylist.Scan(file, [".mp3"], new CancellationToken(canceled: true)));
    }
}
