using Xunit;

namespace KOTU.DocumentModel.Tests;

public sealed class EditorReturnFocusTests
{
    [Theory]
    [InlineData(99L, false)]
    [InlineData(100L, false)]
    [InlineData(101L, true)]
    [InlineData(10700L, true)]
    [InlineData(null, false)]
    public void ImmediateRelayRequiresLatestStateToBeBlurAfterDeparture(long? blur, bool expected)
    {
        var buffer = new VirtualDocumentBuffer("한글");
        var departure = new EditorFocusDeparture(4, buffer, 7, 100);
        Assert.Equal(expected, departure.CanRelay(4, buffer, 7, blur));
    }

    [Fact]
    public void InactiveWindowCannotReuseOtherSurfaceOrStaleSelectionEditOrComposition()
    {
        var buffer = new VirtualDocumentBuffer("한글");
        var departure = new EditorFocusDeparture(4, buffer, 7, 100);
        Assert.False(departure.CanRelay(5, buffer, 7, 105));
        Assert.False(departure.CanRelay(4, new VirtualDocumentBuffer("한글"), 7, 105));
        Assert.False(departure.CanRelay(4, buffer, 8, 105));
        buffer.SetState(buffer.Epoch, 1, new(2, 0, 1, 1), false);
        Assert.False(departure.CanRelay(4, buffer, 7, 105));
        buffer.SetState(buffer.Epoch, 1, new(0, 0, 1, 1), true);
        Assert.False(departure.CanRelay(4, buffer, 7, 105));
        buffer.SetState(buffer.Epoch, 1, new(0, 0, 1, 1), false);
        buffer.Apply(buffer.Epoch, 2, [new EditorDelta(0, 2, "영문")]);
        Assert.False(departure.CanRelay(4, buffer, 7, 105));
    }

    [Theory]
    [InlineData(EditorFocusTarget.DisconnectedTextArea, false, EditorFocusAction.Relay)]
    [InlineData(EditorFocusTarget.DisconnectedTextArea, true, EditorFocusAction.Relay)]
    [InlineData(EditorFocusTarget.Other, false, EditorFocusAction.None)]
    [InlineData(EditorFocusTarget.Other, true, EditorFocusAction.None)]
    [InlineData(EditorFocusTarget.Body, false, EditorFocusAction.None)]
    [InlineData(EditorFocusTarget.Body, true, EditorFocusAction.ResumeStartup)]
    public void OnlyDisconnectedTextAreaMayUseRelay(EditorFocusTarget target, bool startup, EditorFocusAction expected)
    {
        var focus = new EditorReturnFocus(4, 7);
        Assert.True(focus.TryCheck());
        Assert.Equal(expected, focus.Decide(target, startup, 4, 7));
    }

    [Fact]
    public void LostFocusAndDeferredCheckShareOneProbeAndOneDecision()
    {
        var focus = new EditorReturnFocus(4, 7);
        Assert.Equal(EditorFocusAction.None, focus.Decide(EditorFocusTarget.DisconnectedTextArea, false, 4, 7));
        Assert.True(focus.TryCheck());
        Assert.False(focus.TryCheck());
        Assert.Equal(EditorFocusAction.Relay, focus.Decide(EditorFocusTarget.DisconnectedTextArea, false, 4, 7));
        Assert.Equal(EditorFocusAction.None, focus.Decide(EditorFocusTarget.DisconnectedTextArea, false, 4, 7));
        Assert.False(focus.TryCheck());
    }

    [Theory]
    [InlineData(5, 7)]
    [InlineData(4, 8)]
    public void ReplacementOrSelectionMoveInvalidatesAnOutstandingProbe(int sequence, long selection)
    {
        var focus = new EditorReturnFocus(4, 7);
        Assert.True(focus.TryCheck());
        Assert.False(focus.IsCurrent(sequence, selection));
        Assert.Equal(EditorFocusAction.None, focus.Decide(EditorFocusTarget.DisconnectedTextArea, true, sequence, selection));
        Assert.Equal(EditorFocusAction.None, focus.Decide(EditorFocusTarget.DisconnectedTextArea, true, 4, 7));
    }
}
