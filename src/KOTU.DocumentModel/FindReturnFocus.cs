namespace KOTU.DocumentModel;

/// <summary>창 이탈 당시의 검색란 위치만 보관한다. 검색어나 본문은 보관하지 않는다.</summary>
public sealed class FindReturnFocus(int openSequence, int start, int length)
{
    private enum Stage { Inactive, Settling, Refocused, Finished }
    private Stage _stage;

    public bool Matches(int sequence, int selectionStart, int selectionLength) =>
        sequence == openSequence && selectionStart == start && selectionLength == length;

    public bool TryQueue(bool ownsFind, int sequence, int selectionStart, int selectionLength)
    {
        if (_stage != Stage.Inactive) return false;
        _stage = ownsFind && Matches(sequence, selectionStart, selectionLength) ? Stage.Settling : Stage.Finished;
        return _stage == Stage.Settling;
    }

    // 비활성화 때 늦게 온 LostFocus는 건너뛰고 복귀 후의 GotFocus → LostFocus만 구분한다.
    public void ObserveGotFocus()
    {
        if (_stage == Stage.Settling) _stage = Stage.Refocused;
    }

    public bool CanCheckOnLoss => _stage == Stage.Refocused;

    public bool TryBeginRestore(bool stillEligible)
    {
        if (_stage is not (Stage.Settling or Stage.Refocused)) return false;
        _stage = Stage.Finished;
        return stillEligible;
    }
}
