using KOTU.DocumentModel;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace KOTU.Module.Document;

public sealed partial class DocumentView
{
    private EditorReturnFocus? _returnFocus;
    private EditorFocusDeparture? _focusDeparture;
    private FindReturnFocus? _findReturn;

    private bool OwnsFindFocus => !_contentReleased && IsLoaded && XamlRoot is { } root &&
        ReferenceEquals(FindBox.XamlRoot, root) && ReferenceEquals(FocusManager.GetFocusedElement(root), FindBox);

    private bool CanReturnFindFocus() =>
        !_contentReleased && IsLoaded && CanSearchText && FindBox.IsLoaded && FindBox.IsEnabled &&
        FilenameFilterSlot.Visibility != Visibility.Visible &&
        SearchPanel.Visibility == Visibility.Visible && FindBox.Visibility == Visibility.Visible &&
        !_findComposing && !_replaceComposing && !_editorComposing && !_replaceBusy &&
        !_virtualCloseInProgress && !_virtualSaveBarrierInProgress && !_documentSession.IsSaving &&
        !_viewTransitionInProgress && _virtualEditor is not { IsFrozen: true } &&
        !_searchFlyoutOpen && !_searchReturnFocusAfterClose && !HasUnrelatedSearchPopup();

    private bool HandleFindActivation(InputActivationState state, FindReturnFocus? previous)
    {
        if (state == InputActivationState.Deactivated)
        {
            if (!OwnsFindFocus || !CanReturnFindFocus()) return false;
            _findReturn = new FindReturnFocus(_openSeq, FindBox.SelectionStart, FindBox.SelectionLength);
            ObserveReadyFocus();
            return true;
        }
        if (state != InputActivationState.Activated || previous is null ||
            !previous.TryQueue(OwnsFindFocus, _openSeq, FindBox.SelectionStart, FindBox.SelectionLength) ||
            !CanReturnFindFocus()) return false;
        _findReturn = previous;
        ObserveReadyFocus();
        _ = RestoreFindAfterActivationAsync(previous);
        return true;
    }

    private async Task RestoreFindAfterActivationAsync(FindReturnFocus request)
    {
        // 복귀 직후 GotFocus → LostFocus에서 이미 처리했다면 재시도하지 않는다.
        // 두 이벤트가 모두 오지 않는 경우에만 기존 지연 확인을 사용한다.
        await Task.Delay(90);
        if (ReferenceEquals(_findReturn, request)) RestoreFindFocus(request);
    }

    private void RestoreFindFocus(FindReturnFocus request)
    {
        bool Current() => ReferenceEquals(_findReturn, request) &&
            _activation?.State == InputActivationState.Activated && CanReturnFindFocus() &&
            XamlRoot is { } root && ReferenceEquals(root.Content, _readyFocusScope) &&
            ReferenceEquals(root, FindBox.XamlRoot) &&
            request.Matches(_openSeq, FindBox.SelectionStart, FindBox.SelectionLength);

        // 재전달 과정에서만 자동 선택을 억제한다. Select로 새 범위를 쓰면 역방향 선택을 잃는다.
        void PreserveSelection(TextBox sender, TextBoxSelectionChangingEventArgs args)
        {
            if (ReferenceEquals(_findReturn, request)) args.Cancel = true;
        }
        try
        {
            if (!request.TryBeginRestore(Current() && OwnsFindFocus)) return;
            FindBox.SelectionChanging += PreserveSelection;
            try
            {
                // WinUI의 논리 대상이 그대로여도 창 복귀 뒤 네이티브 키 입력이 끊길 수 있다.
                if (!Focus(FocusState.Programmatic) || !Current() || XamlRoot is not { } root ||
                    !ReferenceEquals(FocusManager.GetFocusedElement(root), this)) return;
                FindBox.Focus(FocusState.Programmatic);
            }
            finally { FindBox.SelectionChanging -= PreserveSelection; }
        }
        catch (Exception) { /* 닫힘·재진입 중에는 다른 대상으로 재시도하지 않는다. */ }
        finally { if (ReferenceEquals(_findReturn, request)) EndReturnFocus(); }
    }

    // 창 복귀 시 이미 이 WebView가 WinUI 입력 대상인 경우에만 DOM과의 연결을 확인한다.
    // 셸의 중립 버튼, 본문 밖의 입력란, 다른 창에서 초점을 가져오지 않는다.
    private bool TryBeginReturnFocus(EditorFocusDeparture? departure)
    {
        if (_virtualEditor is not { HasActivated: true } pane || !pane.OwnsPanelShortcutFocus ||
            !CanReturnFocus(pane)) return false;
        var request = _returnFocus = new EditorReturnFocus(_openSeq, pane.SelectionGeneration);
        ObserveReadyFocus();
        // 같은 본문에서 이탈한 뒤의 blur가 확인됐으면 첫 키 전에 동기적으로 WinUI를 연결한다.
        // 기록을 쓸 수 없을 때는 실제 DOM을 확인한다. 최초 활성화의 지연 보정은 유지한다.
        _ = CheckReturnFocusAsync(pane, request, delayed: departure is null, departure: departure);
        return true;
    }

    private bool CanReturnFocus(VirtualEditorPane pane, InputActivationState state = InputActivationState.Activated) =>
        _activation?.State == state && IsLoaded && !_contentReleased &&
        ReferenceEquals(pane, _virtualEditor) && pane.FocusSurfaceAttached &&
        XamlRoot is { } root && ReferenceEquals(root, pane.XamlRoot) &&
        IsActiveEditorAvailable && !IsActiveEditorReadOnly &&
        !_virtualCloseInProgress && !_virtualSaveBarrierInProgress && !_documentSession.IsSaving &&
        !_viewTransitionInProgress && !_editorComposing && !pane.Buffer.IsComposing &&
        !_searchInteractionActive && !_searchFlyoutOpen && !_findComposing && !_replaceComposing &&
        !_replaceBusy && !HasUnrelatedSearchPopup();

    private async Task CheckReturnFocusAsync(VirtualEditorPane pane, EditorReturnFocus request, bool delayed,
        EditorFocusDeparture? departure = null)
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
            var disconnected = departure?.CanRelay(_openSeq, pane.Buffer, pane.SelectionGeneration,
                pane.TakeDisconnectedTextAreaState()) == true;
            var target = disconnected ? EditorFocusTarget.DisconnectedTextArea :
                await pane.ReadReturnFocusAsync().WaitAsync(TimeSpan.FromSeconds(1));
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
        _focusDeparture = null;
        _findReturn = null;
        if (_readyFocus is null) RemoveFocusInputHandlers();
    }
}
