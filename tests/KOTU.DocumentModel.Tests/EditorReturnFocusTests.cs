using Xunit;

namespace KOTU.DocumentModel.Tests;

public sealed class EditorReturnFocusTests
{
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
