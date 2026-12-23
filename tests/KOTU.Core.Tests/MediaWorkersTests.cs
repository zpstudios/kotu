using KOTU.Core.Navigation;
using KOTU.Core.Threading;
using Xunit;

namespace KOTU.Core.Tests;

public class MediaWorkersTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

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
