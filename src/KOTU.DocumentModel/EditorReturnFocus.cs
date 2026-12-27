namespace KOTU.DocumentModel;

public enum EditorFocusTarget { Other, Body, DisconnectedTextArea }
public enum EditorFocusAction { None, ResumeStartup, Relay }

/// <summary>이탈 당시보다 나중에 확인한 동일한 본문·선택의 연결 상실만 사용한다.</summary>
public sealed class EditorFocusDeparture(int sequence, VirtualDocumentBuffer buffer, long generation, long stateAtDeparture)
{
    private readonly string _epoch = buffer.Epoch;
    private readonly int _version = buffer.Version;
    private readonly EditorSelection _selection = buffer.Selection;

    public bool CanRelay(int currentSequence, VirtualDocumentBuffer current, long currentGeneration,
        long? disconnectedState) =>
        disconnectedState > stateAtDeparture &&
        sequence == currentSequence && _epoch == current.Epoch && _version == current.Version &&
        generation == currentGeneration && _selection == current.Selection && !current.IsComposing;
}

/// <summary>한 번의 창 복귀에 대해 LostFocus와 지연 확인 중 한 경로만 본문을 검사한다.</summary>
public sealed class EditorReturnFocus(int openSequence, long selectionGeneration)
{
    private bool _checking;
    private bool _decided;

    public bool IsCurrent(int sequence, long selection) =>
        sequence == openSequence && selection == selectionGeneration;

    public bool TryCheck()
    {
        if (_checking) return false;
        _checking = true;
        return true;
    }

    public EditorFocusAction Decide(EditorFocusTarget target, bool startupPending, int sequence, long selection)
    {
        if (!_checking || _decided) return EditorFocusAction.None;
        _decided = true;
        if (!IsCurrent(sequence, selection)) return EditorFocusAction.None;
        return target switch
        {
            EditorFocusTarget.DisconnectedTextArea => EditorFocusAction.Relay,
            EditorFocusTarget.Body when startupPending => EditorFocusAction.ResumeStartup,
            _ => EditorFocusAction.None
        };
    }
}
