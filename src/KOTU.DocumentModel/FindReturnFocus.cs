namespace KOTU.DocumentModel;

/// <summary>창 이탈 당시의 검색란 위치만 보관한다. 검색어나 본문은 보관하지 않는다.</summary>
public sealed class FindReturnFocus(int openSequence, int start, int length)
{
    private enum Stage { Inactive, Settling, Finished }
    private Stage _stage;

    public bool Matches(int sequence, int selectionStart, int selectionLength) =>
        sequence == openSequence && selectionStart == start && selectionLength == length;

    public bool TryQueue(bool ownsFind, int sequence, int selectionStart, int selectionLength)
    {
        if (_stage != Stage.Inactive) return false;
        _stage = ownsFind && Matches(sequence, selectionStart, selectionLength) ? Stage.Settling : Stage.Finished;
        return _stage == Stage.Settling;
    }

    public bool TryBeginRestore(bool stillEligible)
    {
        if (_stage != Stage.Settling) return false;
        _stage = Stage.Finished;
        return stillEligible;
    }
}
