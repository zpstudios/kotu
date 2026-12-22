namespace KOTU.DocumentModel;

public enum EditorFocusTarget { Other, Body, DisconnectedTextArea }
public enum EditorFocusAction { None, ResumeStartup, Relay }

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
