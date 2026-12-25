using Xunit;

namespace KOTU.DocumentModel.Tests;

public sealed class EditorStartupDeadlineTests
{
    [Fact]
    public async Task LayoutBrowserAndModelWaitsShareTheSameFourSeconds()
    {
        var clock = new Clock();
        using var startup = new EditorStartupDeadline(default, clock: clock);
        clock.Advance(1400);
        var browser = new TaskCompletionSource();
        var assets = InitialEditorText.WaitForStartupAsync(Task.FromResult<string?>("assets"), browser.Task, startup.Token);
        clock.Advance(1800);
        browser.SetResult();
        Assert.Equal("assets", await assets);
        clock.Advance(799);
        startup.Check();
        var loaded = new TaskCompletionSource();
        var pending = loaded.Task.WaitAsync(startup.Token);
        clock.Advance(1);
        Assert.True(startup.Expired);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        loaded.SetResult();
        Assert.ThrowsAny<OperationCanceledException>(startup.Check);
    }

    [Fact]
    public void DelayedTimerCannotAllowActivationAfterSynchronousWorkExceedsDeadline()
    {
        var clock = new Clock();
        using var startup = new EditorStartupDeadline(default, clock: clock);
        clock.Advance(4001, fire: false);
        Assert.False(startup.Token.IsCancellationRequested);
        Assert.True(startup.Expired);
        Assert.Throws<TimeoutException>(startup.Check);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CloseOrCallerCancellationWinsEvenWhenBothTasksAlreadySucceeded(bool close)
    {
        using var lifetime = new CancellationTokenSource();
        using var caller = new CancellationTokenSource();
        using var startup = new EditorStartupDeadline(lifetime.Token, caller.Token);
        (close ? lifetime : caller).Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            InitialEditorText.WaitForStartupAsync(Task.FromResult<string?>("assets"), Task.CompletedTask, startup.Token));
        Assert.True(startup.Expired);
        Assert.Equal(close, lifetime.IsCancellationRequested);
        Assert.ThrowsAny<OperationCanceledException>(startup.Check);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreationThatFinishesAfterTimeoutClosesOnlyItsOwnSurface(bool fault)
    {
        var clock = new Clock();
        using var lifetime = new CancellationTokenSource();
        using var startup = new EditorStartupDeadline(lifetime.Token, clock: clock);
        var browser = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var assets = InitialEditorText.WaitForStartupAsync(Task.FromResult<string?>("assets"), browser.Task, startup.Token);
        clock.Advance(4000);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => assets);
        var closes = 0;
        var cleanup = EditorStartupDeadline.CloseAfterCreationAsync(browser.Task, () => closes++);
        Assert.False(cleanup.IsCompleted);
        Assert.Equal(0, closes);
        using var replacement = new EditorStartupDeadline(lifetime.Token);
        if (fault) browser.SetException(new IOException()); else browser.SetResult();
        await cleanup;
        Assert.Equal(1, closes);
        replacement.Check();
        Assert.False(lifetime.IsCancellationRequested);
    }

    [Fact]
    public async Task SuccessfulStartupReleasesItsTimerAndLeavesTheEditorLifetimeIndependent()
    {
        var clock = new Clock();
        using var lifetime = new CancellationTokenSource();
        using var caller = new CancellationTokenSource();
        CancellationToken startupToken;
        using (var startup = new EditorStartupDeadline(lifetime.Token, caller.Token, clock))
        {
            startupToken = startup.Token;
            Assert.Equal("assets", await InitialEditorText.WaitForStartupAsync(
                Task.FromResult<string?>("assets"), Task.CompletedTask, startupToken));
            startup.Check();
        }
        Assert.True(clock.TimerDisposed);
        caller.Cancel();
        clock.Advance(6000);
        Assert.False(startupToken.IsCancellationRequested);
        Assert.False(lifetime.IsCancellationRequested);
        var closed = false;
        await EditorStartupDeadline.CloseAfterCreationAsync(null, () => closed = true);
        Assert.True(closed);
    }

    [Fact]
    public void ReadyCanArriveBeforeNavigationCompletionOrBeforeTheSamePageMarker()
    {
        var editor = new EditorSurfaceLifetime();
        editor.BeginNavigation(1);
        Assert.False(editor.BeginReadyProbe(1, ready: true));
        Assert.False(editor.MissingReady(1, ready: false));
        editor.BeginNavigation(2);
        Assert.True(editor.BeginReadyProbe(2, ready: false));
        Assert.False(editor.BeginReadyProbe(2, ready: false));
        Assert.False(editor.MissingReady(2, ready: true));
        Assert.False(editor.MissingReady(2, ready: false));
    }

    [Fact]
    public void OnlyMatchingCompletionAndMarkerCanProveScriptDidNotStart()
    {
        var editor = new EditorSurfaceLifetime();
        editor.BeginNavigation(7);
        Assert.False(editor.BeginReadyProbe(8, ready: false));
        Assert.True(editor.BeginReadyProbe(7, ready: false));
        editor.BeginNavigation(9);
        Assert.False(editor.MissingReady(7, ready: false));
        Assert.True(editor.BeginReadyProbe(9, ready: false));
        Assert.False(editor.MissingReady(7, ready: false));
        Assert.True(editor.MissingReady(9, ready: false));
        Assert.False(editor.MissingReady(9, ready: false));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TerminalSurfaceIgnoresLatePageAndModelSignals(bool released)
    {
        var editor = new EditorSurfaceLifetime();
        editor.BeginNavigation(7);
        Assert.True(editor.BeginReadyProbe(7, ready: false));
        editor.RequestModel();
        if (released) editor.Release(); else editor.Fail();
        Assert.False(editor.MissingReady(7, ready: false));
        Assert.False(editor.MissingLoaded(loaded: false));
    }

    [Fact]
    public void FirstStateOnlyProvesMissingLoadedAfterTheModelRequest()
    {
        var editor = new EditorSurfaceLifetime();
        Assert.False(editor.MissingLoaded(loaded: false));
        editor.RequestModel();
        Assert.True(editor.MissingLoaded(loaded: false));
        Assert.False(editor.MissingLoaded(loaded: true));
    }

    private sealed class Clock : TimeProvider
    {
        private long _ticks;
        private Alarm? _alarm;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _ticks;
        public bool TimerDisposed => _alarm is { Disposed: true };

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Assert.Null(_alarm);
            _alarm = new Alarm(this, callback, state);
            _alarm.Change(dueTime, period);
            return _alarm;
        }

        public void Advance(int milliseconds, bool fire = true)
        {
            _ticks += TimeSpan.FromMilliseconds(milliseconds).Ticks;
            if (fire) _alarm?.Fire();
        }

        private sealed class Alarm(Clock clock, TimerCallback callback, object? state) : ITimer
        {
            private long _due;
            public bool Disposed { get; private set; }
            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                if (Disposed) return false;
                _due = dueTime == Timeout.InfiniteTimeSpan ? long.MaxValue : clock._ticks + dueTime.Ticks;
                return true;
            }
            public void Fire()
            {
                if (Disposed || clock._ticks < _due) return;
                _due = long.MaxValue;
                callback(state);
            }
            public void Dispose() => Disposed = true;
            public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
        }
    }
}
