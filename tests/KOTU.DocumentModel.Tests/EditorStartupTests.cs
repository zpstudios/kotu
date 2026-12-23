using Xunit;

namespace KOTU.DocumentModel.Tests;

public sealed class EditorStartupTests
{
    [Fact]
    public void OnlyTheExpectedNavigationCanEndStartupEarly()
    {
        var surface = new EditorSurfaceLifetime();
        Assert.False(surface.NavigationFailed(0, success: false));
        surface.BeginNavigation(7);
        surface.BeginNavigation(9);
        Assert.False(surface.NavigationFailed(7, success: false));
        Assert.False(surface.NavigationFailed(10, success: false));
        Assert.True(surface.NavigationFailed(9, success: false));
        Assert.False(surface.NavigationFailed(9, success: false));
    }

    [Fact]
    public void FinishedOrClosedSurfaceIgnoresLateFailure()
    {
        var surface = new EditorSurfaceLifetime();
        surface.BeginNavigation(1);
        Assert.False(surface.NavigationFailed(1, success: true));
        Assert.False(surface.NavigationFailed(1, success: false));
        surface.BeginNavigation(2);
        surface.Release();
        Assert.False(surface.NavigationFailed(2, success: false));
    }

    [Fact]
    public void BrowserIsPreparedOnceAndOnlyTheLastDocumentStartsIdleTime()
    {
        var lifetime = new EditorBrowserLifetime();
        Assert.False(lifetime.TryPrepare());
        Assert.True(lifetime.Enter());
        Assert.True(lifetime.TryPrepare());
        Assert.True(lifetime.Enter());
        Assert.False(lifetime.TryPrepare());
        Assert.Null(lifetime.Leave(successful: false));
        Assert.False(lifetime.Closed);
        var idle = Assert.IsType<long>(lifetime.Leave(successful: true));
        Assert.True(lifetime.TryExpire(idle));
        Assert.True(lifetime.Closed);
        Assert.False(lifetime.Enter());
    }

    [Fact]
    public void RapidReopenInvalidatesOldExpiryEvenAfterAnotherClose()
    {
        var lifetime = new EditorBrowserLifetime();
        lifetime.Enter();
        lifetime.TryPrepare();
        var first = Assert.IsType<long>(lifetime.Leave(successful: true));
        Assert.True(lifetime.Enter());
        Assert.False(lifetime.TryExpire(first));
        Assert.False(lifetime.TryPrepare());
        var next = Assert.IsType<long>(lifetime.Leave(successful: true));
        Assert.False(lifetime.TryExpire(first));
        Assert.True(lifetime.TryExpire(next));
    }

    [Fact]
    public void FailedOrUnpreparedEditorDoesNotKeepBrowserAlive()
    {
        var lifetime = new EditorBrowserLifetime();
        lifetime.Enter();
        Assert.Null(lifetime.Leave(successful: false));
        Assert.True(lifetime.Closed);
        Assert.False(lifetime.TryPrepare());

        var reused = new EditorBrowserLifetime();
        reused.Enter();
        reused.TryPrepare();
        var idle = Assert.IsType<long>(reused.Leave(successful: true));
        reused.Enter();
        Assert.Null(reused.Leave(successful: false));
        Assert.True(reused.Closed);
        Assert.False(reused.TryExpire(idle));
    }

    [Fact]
    public void ClosingOneWindowPreventsLateWarmupWithoutEndingAnotherWindow()
    {
        var first = new EditorBrowserLifetime();
        var second = new EditorBrowserLifetime();
        first.Enter();
        second.Enter();
        first.Close();
        Assert.False(first.TryPrepare());
        Assert.Null(first.Leave(successful: true));
        Assert.True(second.TryPrepare());
        Assert.False(second.Closed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FocusHasOneAttemptAndAtMostOneCorrection(bool confirmed)
    {
        var focus = new EditorStartupFocus();
        var first = Assert.IsType<long>(focus.TryBegin());
        Assert.Null(focus.TryBegin());
        Assert.Equal(!confirmed, focus.NeedsRetry(first, confirmed));
        if (!confirmed)
        {
            var second = Assert.IsType<long>(focus.TryBegin());
            Assert.False(focus.NeedsRetry(second, confirmed: false));
        }
        focus.SetActive(true);
        Assert.Null(focus.TryBegin());
    }

    [Fact]
    public void HiddenWindowSendsOneLogicalRequestAndReservesActiveCorrection()
    {
        var focus = new EditorStartupFocus();
        focus.SetActive(false);
        var first = Assert.IsType<long>(focus.TryBegin());
        Assert.False(focus.NeedsRetry(first, confirmed: false));
        Assert.Null(focus.TryBegin());
        focus.SetActive(true);
        var second = Assert.IsType<long>(focus.TryBegin());
        Assert.True(focus.NeedsRetry(second, confirmed: false));
        Assert.NotNull(focus.TryBegin());
    }

    [Fact]
    public void InactiveResponseCannotSettleNewActivation()
    {
        var focus = new EditorStartupFocus();
        focus.SetActive(false);
        var first = Assert.IsType<long>(focus.TryBegin());
        focus.SetActive(true);
        var second = Assert.IsType<long>(focus.TryBegin());
        Assert.False(focus.NeedsRetry(first, confirmed: true));
        Assert.True(focus.NeedsRetry(second, confirmed: false));
    }

    [Fact]
    public void InteractionDuringReadSuppressesEvenFirstLogicalRequest()
    {
        var focus = new EditorStartupFocus();
        focus.SetActive(false);
        focus.Cancel();
        Assert.Null(focus.TryBegin());
        focus.SetActive(true);
        Assert.Null(focus.TryBegin());
    }

    [Fact]
    public void UserActionOrReplacementCancelsLateFocusAndFutureActivation()
    {
        var focus = new EditorStartupFocus();
        var ticket = Assert.IsType<long>(focus.TryBegin());
        focus.Cancel();
        Assert.False(focus.NeedsRetry(ticket, confirmed: false));
        focus.SetActive(false);
        focus.SetActive(true);
        Assert.Null(focus.TryBegin());
    }
}
