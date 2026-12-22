using KOTU.DocumentModel;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace KOTU.Module.Document;

public sealed partial class DocumentView
{
    private EditorReturnFocus? _returnFocus;

    // 창 복귀 시 이미 이 WebView가 WinUI 입력 대상인 경우에만 DOM과의 연결을 확인한다.
    // 셸의 중립 버튼, 본문 밖의 입력란, 다른 창에서 초점을 가져오지 않는다.
    private bool TryBeginReturnFocus()
    {
        if (_virtualEditor is not { HasActivated: true } pane || !pane.OwnsPanelShortcutFocus ||
            !CanReturnFocus(pane)) return false;
        var request = _returnFocus = new EditorReturnFocus(_openSeq, pane.SelectionGeneration);
        ObserveReadyFocus();
        _ = CheckReturnFocusAsync(pane, request, delayed: true);
        return true;
    }

    private bool CanReturnFocus(VirtualEditorPane pane) =>
        _activation?.State == InputActivationState.Activated && IsLoaded && !_contentReleased &&
        ReferenceEquals(pane, _virtualEditor) && pane.FocusSurfaceAttached &&
        XamlRoot is { } root && ReferenceEquals(root, pane.XamlRoot) &&
        IsActiveEditorAvailable && !IsActiveEditorReadOnly &&
        !_virtualCloseInProgress && !_virtualSaveBarrierInProgress && !_documentSession.IsSaving &&
        !_viewTransitionInProgress && !_editorComposing && !pane.Buffer.IsComposing &&
        !_searchInteractionActive && !_searchFlyoutOpen && !_findComposing && !_replaceComposing &&
        !_replaceBusy && !HasUnrelatedSearchPopup();

    private async Task CheckReturnFocusAsync(VirtualEditorPane pane, EditorReturnFocus request, bool delayed)
    {
        // LostFocus가 활성화보다 수십 ms 늦거나 생략되는 경우에 대비한 단발성 확인.
        if (delayed) await Task.Delay(60);
        if (!ReferenceEquals(request, _returnFocus) || !request.TryCheck()) return;
        bool Current() => ReferenceEquals(request, _returnFocus) &&
            request.IsCurrent(_openSeq, pane.SelectionGeneration) && CanReturnFocus(pane) &&
            ReferenceEquals(_readyFocusScope, XamlRoot?.Content);
        try
        {
            if (!Current() || !pane.OwnsPanelShortcutFocus) return;
            var target = await pane.ReadReturnFocusAsync().WaitAsync(TimeSpan.FromSeconds(1));
            if (!Current() || !pane.OwnsPanelShortcutFocus) return;
            var action = request.Decide(target, _readyFocus is not null, _openSeq, pane.SelectionGeneration);
            if (action == EditorFocusAction.ResumeStartup && _readyFocus is { } startup)
            {
                QueueReadyFocus(startup);
                return;
            }
            if (action != EditorFocusAction.Relay) return;

            // 같은 WebView에 Focus를 반복하면 WinUI가 연결을 다시 만들지 않는다.
            // 이 문서 루트를 거쳐 즉시 돌려주며 각 동기 포커스 이벤트의 재진입을 검사한다.
            if (!Focus(FocusState.Programmatic) || !Current() || XamlRoot is not { } root ||
                !ReferenceEquals(FocusManager.GetFocusedElement(root), this)) return;
            await pane.FocusEditorAsync(stillCurrent: () => Current() && pane.OwnsPanelShortcutFocus);
        }
        catch (Exception) { /* 닫힘·대상 교체·런타임 오류 시 자동 재시도나 대화상자 없이 종료한다. */ }
        finally { if (ReferenceEquals(request, _returnFocus)) EndReturnFocus(); }
    }

    private void EndReturnFocus()
    {
        _returnFocus = null;
        if (_readyFocus is null) RemoveFocusInputHandlers();
    }
}
