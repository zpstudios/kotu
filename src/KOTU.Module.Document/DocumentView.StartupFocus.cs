using KOTU.DocumentModel;
using KOTU.Input;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace KOTU.Module.Document;

public sealed partial class DocumentView
{
    private EditorStartupFocus? _readyFocus;
    private bool _readyFocusFromNewFileButton;
    private UIElement? _readyFocusScope;
    private InputActivationListener? _activation;
    private int _readyFocusSequence;

    private void RequestReadyFocus(bool fromNewFileButton = false)
    {
        CancelReadyFocus();
        _readyFocus = new();
        _readyFocusFromNewFileButton = fromNewFileButton;
        _readyFocusSequence = _openSeq;
        ObserveReadyFocus();
    }

    private void ObserveReadyFocus()
    {
        if (XamlRoot is not { Content: { } scope } root) return;
        if (_readyFocusScope is null && (_readyFocus is not null || _returnFocus is not null || _findReturn is not null))
        {
            _readyFocusScope = scope;
            // 관찰만 한다. 입력 자체를 소비하거나 나중에 재생하지 않는다.
            scope.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnStartupPointer), true);
            scope.AddHandler(UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnStartupKey), true);
        }
        try
        {
            if (_activation is null)
            {
                if (_readyFocus is null && _virtualEditor is not { IsReady: true, HasActivated: true } && !OwnsFindFocus) return;
                if (root.ContentIslandEnvironment is not { } environment) return;
                _activation = InputActivationListener.GetForWindowId(environment.AppWindowId);
                if (_activation is null) return;
                _activation.InputActivationChanged += OnStartupActivation;
            }
            _readyFocus?.SetActive(_activation.State != InputActivationState.Deactivated);
        }
        catch (Exception) { /* 창 활성화 관찰을 지원하지 않는 호스트는 준비 시점만 사용한다. */ }
    }

    private void OnStartupPointer(object sender, PointerRoutedEventArgs args) => CancelReadyFocus();
    private void OnStartupKey(object sender, KeyRoutedEventArgs args) => CancelReadyFocus();

    private void OnStartupActivation(InputActivationListener sender, InputActivationListenerActivationChangedEventArgs args)
    {
        if (!ReferenceEquals(sender, _activation)) return;
        var find = _findReturn;
        var departure = _focusDeparture;
        EndReturnFocus();
        var active = sender.State == InputActivationState.Activated;
        _readyFocus?.SetActive(active);
        if (HandleFindActivation(sender.State, find)) return;
        if (!active)
        {
            if (sender.State == InputActivationState.Deactivated &&
                _virtualEditor is { HasActivated: true } pane && pane.OwnsPanelShortcutFocus &&
                CanReturnFocus(pane, InputActivationState.Deactivated))
                _focusDeparture = new(_openSeq, pane.Buffer, pane.SelectionGeneration, pane.FocusStateSequence);
            return;
        }
        if (TryBeginReturnFocus(departure)) return;
        if (_readyFocus is { } request) QueueReadyFocus(request);
    }

    private void QueueReadyFocus(EditorStartupFocus request) =>
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (ReferenceEquals(request, _readyFocus)) CompleteReadyFocus();
        });

    private bool CanGiveReadyFocus(object? focused)
    {
        if (_readyFocusSequence != _openSeq || !ReferenceEquals(_readyFocusScope, XamlRoot?.Content) ||
            _virtualCloseInProgress || _virtualSaveBarrierInProgress || _viewTransitionInProgress ||
            _editorComposing || _searchInteractionActive || _searchFlyoutOpen || HasUnrelatedSearchPopup() ||
            _virtualEditor is { IsFrozen: true } or { HasAcceptedEdits: true }) return false;
        if (focused is null || ReferenceEquals(focused, this) || ReferenceEquals(focused, EditorBox) ||
            _virtualEditor?.OwnsPanelShortcutFocus == true) return true;
        if (_readyFocusFromNewFileButton && _untitled && ReferenceEquals(focused, NewFileButton)) return true;
        return focused is FrameworkElement { Tag: HotkeySupport.NeutralShellFocusTag };
    }

    private async Task GiveReadyFocusAsync(VirtualEditorPane pane, EditorStartupFocus request, long ticket)
    {
        var confirmed = false;
        try
        {
            await pane.FocusEditorAsync();
            if (!ReferenceEquals(request, _readyFocus) || !ReferenceEquals(pane, _virtualEditor)) return;
            if (request.IsActive) confirmed = await pane.HasInitialTextFocusAsync();
        }
        catch (Exception) { /* 창 표시 전의 일시적인 실패는 사용자 조작이 없을 때만 한 번 보정한다. */ }
        if (ReferenceEquals(request, _readyFocus) && ReferenceEquals(pane, _virtualEditor) &&
            request.NeedsRetry(ticket, confirmed)) QueueReadyFocus(request);
    }

    private void CancelReadyFocus()
    {
        _readyFocus?.Cancel();
        _readyFocus = null;
        _readyFocusFromNewFileButton = false;
        EndReturnFocus();
        if (_virtualEditor is not { IsReady: true } && !OwnsFindFocus) StopEditorActivation();
    }

    private void RemoveFocusInputHandlers()
    {
        if (_readyFocusScope is { } scope)
        {
            _readyFocusScope = null;
            scope.RemoveHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnStartupPointer));
            scope.RemoveHandler(UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnStartupKey));
        }
    }

    private void StopEditorActivation()
    {
        EndReturnFocus();
        if (_activation is not { } activation) return;
        _activation = null;
        try { activation.InputActivationChanged -= OnStartupActivation; }
        catch (Exception) { /* 창이 이미 닫힘 */ }
    }
}
