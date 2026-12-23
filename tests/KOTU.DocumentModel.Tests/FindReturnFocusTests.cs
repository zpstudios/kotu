using Xunit;

namespace KOTU.DocumentModel.Tests;

public sealed class FindReturnFocusTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(4, 0)]
    [InlineData(0, 4)]
    [InlineData(1, 2)]
    public void SameFindCanReturnOnceWithItsOriginalCaretOrRange(int start, int length)
    {
        var request = new FindReturnFocus(7, start, length);
        Assert.True(request.TryQueue(true, 7, start, length));
        Assert.True(request.Matches(7, start, length));
        Assert.False(request.TryQueue(true, 7, start, length));
        Assert.True(request.TryBeginRestore(stillEligible: true));
        Assert.False(request.TryBeginRestore(stillEligible: true));
    }

    [Theory]
    [InlineData(false, 7, 1, 2)]
    [InlineData(true, 8, 1, 2)]
    [InlineData(true, 7, 2, 2)]
    [InlineData(true, 7, 1, 0)]
    public void DifferentTargetDocumentOrSelectionInvalidatesTheReturn(bool ownsFind, int sequence, int start, int length)
    {
        var request = new FindReturnFocus(7, 1, 2);
        Assert.False(request.TryQueue(ownsFind, sequence, start, length));
        Assert.False(request.TryQueue(true, 7, 1, 2));
        Assert.False(request.TryBeginRestore(stillEligible: true));
    }

    [Fact]
    public void OnlyGotFocusAfterActivationArmsAnImmediateCheckOnLoss()
    {
        var request = new FindReturnFocus(7, 4, 0);
        request.ObserveGotFocus();
        Assert.False(request.CanCheckOnLoss);
        Assert.True(request.TryQueue(true, 7, 4, 0));
        Assert.False(request.CanCheckOnLoss);
        request.ObserveGotFocus();
        Assert.True(request.CanCheckOnLoss);
        Assert.True(request.TryBeginRestore(stillEligible: true));
        // The relay's own focus events and the late timer cannot start a second relay.
        Assert.False(request.CanCheckOnLoss);
        request.ObserveGotFocus();
        Assert.False(request.CanCheckOnLoss);
        Assert.False(request.TryBeginRestore(stillEligible: true));
    }

    [Fact]
    public void IneligibleFocusLossAlsoCancelsTheDelayedCheck()
    {
        var request = new FindReturnFocus(7, 1, 2);
        Assert.True(request.TryQueue(true, 7, 1, 2));
        request.ObserveGotFocus();
        Assert.True(request.CanCheckOnLoss);
        Assert.False(request.TryBeginRestore(stillEligible: false));
        Assert.False(request.CanCheckOnLoss);
        Assert.False(request.TryBeginRestore(stillEligible: true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingFocusLossLeavesTheTimerAsTheOnlyCheck(bool gotFocus)
    {
        var request = new FindReturnFocus(7, 1, 2);
        Assert.True(request.TryQueue(true, 7, 1, 2));
        if (gotFocus) request.ObserveGotFocus();
        Assert.True(request.TryBeginRestore(stillEligible: true));
        request.ObserveGotFocus();
        Assert.False(request.CanCheckOnLoss);
        Assert.False(request.TryBeginRestore(stillEligible: true));
    }

    [Fact]
    public void LosingEligibilityDuringActivationCannotTriggerALateRestore()
    {
        var request = new FindReturnFocus(7, 4, 0);
        Assert.False(request.TryBeginRestore(stillEligible: true));
        Assert.True(request.TryQueue(true, 7, 4, 0));
        Assert.False(request.TryBeginRestore(stillEligible: false));
        Assert.False(request.TryBeginRestore(stillEligible: true));
    }

    [Fact]
    public void QueuedReturnRechecksCaretAndDocumentAfterDispatch()
    {
        var request = new FindReturnFocus(7, 4, 0);
        Assert.True(request.TryQueue(true, 7, 4, 0));
        Assert.False(request.Matches(8, 4, 0));
        Assert.False(request.Matches(7, 3, 0));
        Assert.False(request.Matches(7, 0, 4));
    }
}
