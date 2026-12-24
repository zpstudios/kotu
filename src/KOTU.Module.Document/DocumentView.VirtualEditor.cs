using KOTU.DocumentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using KOTU.Core.Contracts;

namespace KOTU.Module.Document;

public sealed partial class DocumentView : IContentLifetime, IEditorEscapeSource, IEditorPanelShortcutSource, IEditorFullscreenShortcutSource
{
    public event Action<EditorFullscreenShortcut>? EditorFullscreenShortcutRequested;
    public bool OwnsNativeFullscreenShortcutFocus => !_contentReleased && IsLoaded &&
        !_viewTransitionInProgress && !_virtualCloseInProgress && !_virtualSaveBarrierInProgress &&
        XamlRoot is { } root && FocusManager.GetFocusedElement(root) is { } focused &&
        ((ReferenceEquals(focused, EditorBox) && _virtualEditor is null && IsActiveEditorAvailable && !_editorComposing) ||
         (ReferenceEquals(focused, FindBox) && !_findComposing) ||
         (ReferenceEquals(focused, ReplaceBox) && !_replaceComposing));
    public event Action<EditorPanelShortcut>? EditorPanelShortcutRequested;
    public event Action? EditorEscapeRequested;
    private VirtualEditorPane? _virtualEditor;
    private VirtualEditorPane? _nativeInitialTextDeferredFor;
    private bool _virtualCloseInProgress;
    private bool _virtualSaveBarrierInProgress;
    private bool _viewTransitionInProgress;
    private bool _contentReleased;
    private bool _nativeRecovery;
    private Button? _recoverEditorButton;
    private bool _recoveryInProgress;
    private sealed class CloseAttempt(VirtualEditorPane pane)
    {
        public VirtualEditorPane Pane { get; } = pane;
        public long? FreezeOwner { get; set; }
        public bool Started { get; set; }
    }
    private CloseAttempt? _closeAttempt;
    private bool VirtualEditorGate => !KOTU.Core.Integration.DistributionPolicy.IsStandalone &&
        Environment.GetEnvironmentVariable("KOTU_NATIVE_TEXT_EDITOR") != "1";

    // 본문 소유권을 먼저 세우고, 외부 이벤트 구독과 비동기 로드는 나중에 시작한다.
    // ApplyLoadedText의 baseline·dirty·검색은 준비 단계부터 이 버퍼를 읽는다.
    private VirtualEditorPane? PrepareVirtualEditor(string text, bool deferNativeText)
    {
        VirtualEditorPane? creatingPane = null;
        try
        {
            var pane = creatingPane = new VirtualEditorPane(text);
            long selectionGeneration = 0;
            _virtualEditor = pane;
            _nativeInitialTextDeferredFor = deferNativeText ? pane : null;
            pane.Changed += changes =>
            {
                if (!ReferenceEquals(pane, _virtualEditor)) return;
                CancelReadyFocus();
                _textRevision++;
                _textSnapshot = null;
                QueueTextSearch();
                QueueSplitPreview();
                // 델타는 원본 좌표 내림차순이므로 기존 변경 폭 병합을 그대로 재사용한다.
                foreach (var change in changes) MergeEdit(change.Offset, change.Length, change.Text.Length);
                UpdateChangedText();
                if (pane.Buffer.Length != _documentSession.BaselineText.Length)
                { _dirtyTimer?.Stop(); SetDirty(true); }
                else { DirtyTimer.Stop(); DirtyTimer.Start(); }
            };
            pane.StateChanged += () =>
            {
                if (!ReferenceEquals(pane, _virtualEditor)) return;
                if (selectionGeneration != pane.SelectionGeneration)
                {
                    selectionGeneration = pane.SelectionGeneration;
                    _searchSelectionRequests.Cancel();
                }
                var wasComposing = _editorComposing;
                _editorComposing = pane.Buffer.IsComposing;
                if (wasComposing != _editorComposing)
                {
                    QueueSplitPreview();
                    if (_editorComposing)
                    {
                        // 조합을 취소해 본문과 커서가 그대로여도 이전 창 복귀 요청은 되살리지 않는다.
                        CancelReadyFocus();
                        InvalidateTextSearch();
                        UpdateSearchPresentation();
                    }
                    else QueueTextSearch();
                }
                UpdateTextPosition();
                SynchronizeSearchSelection();
            };
            pane.PanelShortcutRequested += request =>
            {
                if (ReferenceEquals(pane, _virtualEditor) && !_contentReleased && IsLoaded &&
                    IsActiveEditorAvailable && pane.OwnsPanelShortcutFocus)
                    EditorPanelShortcutRequested?.Invoke(request);
            };
            pane.FullscreenShortcutRequested += request =>
            {
                bool Current() => ReferenceEquals(pane, _virtualEditor) && !_contentReleased && IsLoaded &&
                    IsActiveEditorAvailable && !_viewTransitionInProgress && !_virtualCloseInProgress &&
                    !_virtualSaveBarrierInProgress && pane.OwnsPanelShortcutFocus;
                if (Current()) EditorFullscreenShortcutRequested?.Invoke(request.WithLifetime(Current));
            };
            pane.Shortcut += key => { if (ReferenceEquals(pane, _virtualEditor)) OnVirtualShortcut(key); };
            pane.FocusSurfaceLoaded += () => { if (ReferenceEquals(pane, _virtualEditor)) CompleteReadyFocus(); };
            pane.FocusSurfaceLost += () =>
            {
                if (ReferenceEquals(pane, _virtualEditor) && _returnFocus is { } request)
                    _ = CheckReturnFocusAsync(pane, request, delayed: false);
            };
            pane.ActionFailed += reason => { if (ReferenceEquals(pane, _virtualEditor)) _ = ShowMessageAsync("Could not edit text", reason); };
            pane.Failed += reason =>
            {
                if (!ReferenceEquals(pane, _virtualEditor)) return;
                HandleVirtualFailure(pane);
            };
            pane.ZoomRequested += steps => { if (ReferenceEquals(pane, _virtualEditor)) RequestVirtualZoom(steps); };
            return pane;
        }
        catch (Exception)
        {
            // 아직 표시·로드하지 않은 준비 실패는 원래 네이티브 대입으로 돌아간다.
            if (creatingPane is not null && ReferenceEquals(creatingPane, _virtualEditor)) CloseVirtualEditor();
            else creatingPane?.Close();
            _nativeRecovery = true;
            return null;
        }
    }

    private async void TryOpenVirtualEditor(VirtualEditorPane? preparedPane = null, int? preparedSequence = null,
        bool fromNewFileButton = false)
    {
        var seq = _openSeq;
        if (preparedSequence is { } expectedSequence && seq != expectedSequence) return;
        VirtualEditorPane? pane;
        if (preparedPane is null)
        {
            if (!VirtualEditorGate || _contentReleased || _nativeRecovery || _renderMode || _htmlMode ||
                _capped || _truncated || _virtualEditor is not null || (_path is null && !_untitled)) return;
            pane = PrepareVirtualEditor(NormalizeNewlines(EditorText), deferNativeText: false);
            if (pane is null) return;
        }
        else
        {
            // ContentOpened 콜백이 콘텐츠를 교체·해제했으면 예전 준비본을 시작하지 않는다.
            if (_contentReleased || seq != preparedSequence || !ReferenceEquals(preparedPane, _virtualEditor)) return;
            pane = preparedPane;
        }
        _editorFocusPending = false;
        if (_viewMode) CancelReadyFocus();
        else if (preparedSequence is null) RequestReadyFocus(fromNewFileButton);
        bool ok;
        try
        {
            SubscribeVirtualAppearance();
            if (!ReferenceEquals(pane, _virtualEditor) || pane.IsFailed) return;
            object visual;
            try { visual = GetVirtualVisualOptions(); }
            catch (Exception ex) { FailVirtualAppearance(ex); return; }
            TextSurface.Children.Insert(0, pane);
            if (_contentReleased || seq != _openSeq || !ReferenceEquals(pane, _virtualEditor)) return;
            EditorBox.Visibility = Visibility.Collapsed;
            EditorExcerpt.Text = InitialEditorText.StartupExcerpt(pane.Buffer.Text);
            EditorLoading.Visibility = Visibility.Visible;
            _decor.Suspend();
            UpdateSearchAvailability();
            UpdateEditorActions();
            ok = await pane.LoadAsync(EditorBox.IsReadOnly, visual);
        }
        catch (Exception ex)
        {
            if (!_contentReleased && seq == _openSeq && ReferenceEquals(pane, _virtualEditor))
                pane.MarkFailed("The editor could not be initialized. " + ex.Message);
            return;
        }
        if (seq != _openSeq || !ReferenceEquals(pane, _virtualEditor)) { pane.Close(); return; }
        if (ok)
        {
            HideEditorLoading();
            _nativeInitialTextDeferredFor = null;
            // activate 전에 부착되지 않았던 표면도 확인한다. 처리 중인 초점 요청은 중복 전송하지 않는다.
            CompleteReadyFocus();
            RefreshActiveEditorSurface();
            QueueTextSearch();
            return;
        }
        ReturnToNativeAfterInitialFailure(pane);
    }

    private void OnVirtualShortcut(string key)
    {
        // 실제 Esc 입력 없이도 창이 초점을 잃으면 이 알림이 오므로 초점 복구를 취소하지 않는다.
        if (key == "escape-released") { TryTextSearchCommand(TextSearchCommand.EscapeReleased); return; }
        CancelReadyFocus();
        if (_virtualEditor is not { IsReady: true, IsFailed: false } pane || pane.Buffer.IsComposing ||
            !IsActiveEditorAvailable || _contentReleased || !IsLoaded || XamlRoot is null || !pane.IsLoaded) return;
        if (key == "body-interaction") { _searchInteractionActive = _searchFlyoutDismissed = false; return; }
        switch (key)
        {
            case "focus-previous": MoveVirtualFocus(FocusNavigationDirection.Previous); break;
            case "focus-next": MoveVirtualFocus(FocusNavigationDirection.Next); break;
            case "ctrl+s": _ = SaveAsync(); break;
            case "ctrl+f": TryTextSearchCommand(TextSearchCommand.Find); break;
            case "ctrl+h": TryTextSearchCommand(TextSearchCommand.Replace); break;
            case "ctrl+p": if (CanPrintNow) PrintRequested?.Invoke(); break;
            case "next": TryTextSearchCommand(TextSearchCommand.Next); break;
            case "previous": TryTextSearchCommand(TextSearchCommand.Previous); break;
            case "zoom-in": RequestVirtualZoom(1); break;
            case "zoom-out": RequestVirtualZoom(-1); break;
            case "zoom-original": RequestVirtualZoom(0, original: true); break;
            case "escape":
                if (!TryTextSearchCommand(TextSearchCommand.ReturnToDocument)) EditorEscapeRequested?.Invoke();
                break;
        }
    }

    private void MoveVirtualFocus(FocusNavigationDirection direction)
    {
        if (XamlRoot is { } root && !FocusManager.TryMoveFocus(direction, new FindNextElementOptions { SearchRoot = root.Content }))
            FindBox.Focus(FocusState.Keyboard);
    }

    private void RefreshActiveEditorSurface()
    {
        if (_contentReleased) return;
        var visible = !_renderMode && !_htmlMode && !IsTruncatedHtml &&
            (_path is not null || _untitled) && _pdfPane is not { Visibility: Visibility.Visible };
        EditorBox.Visibility = visible && _virtualEditor is null ? Visibility.Visible : Visibility.Collapsed;
        if (_virtualEditor is { } pane) pane.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (_virtualEditor is null) _decor.Resume(); else _decor.Suspend();
        QueueVirtualAppearance();
        UpdateZoomText();
        if (!IsPdfFitBranch) ShowTextFitState();
        UpdateDecorToggles();
        UpdateViewToggle();
        UpdatePrintButton();
        UpdateSearchAvailability();
        UpdateEditorActions();
    }

    private void UpdateEditorActions()
    {
        UpdateSaveAvailability();
        UpdateZoomText();
        if (!IsPdfFitBranch) ShowTextFitState();
        UpdateDecorToggles();
        UpdateViewToggle();
        UpdatePrintButton();
    }

    private void UpdateSaveAvailability()
    {
        SaveButton.IsEnabled = _dirty && !_contentReleased && !_viewTransitionInProgress &&
            (_virtualEditor is null || _virtualEditor is { IsReady: true, IsFailed: false });
    }

    private void CompleteReadyFocus()
    {
        if (!IsLoaded || _contentReleased) return;
        ObserveReadyFocus();
        if (_readyFocus is not { } request || _viewMode || _returnFocus is not null) return;
        if (!IsActiveEditorAvailable || !ReferenceEquals(request, _readyFocus)) return;
        var focused = XamlRoot is { } root ? FocusManager.GetFocusedElement(root) : null;
        if (!CanGiveReadyFocus(focused)) { CancelReadyFocus(); return; }
        if (_virtualEditor is not { } pane)
        {
            CancelReadyFocus();
            _ = FocusActiveEditorAsync();
            return;
        }
        if (pane.FocusSurfaceAttached && request.TryBegin() is { } ticket)
            _ = GiveReadyFocusAsync(pane, request, ticket);
    }

    private async Task ChangeViewModeAsync()
    {
        if (!CanToggleViewMode) return;
        var seq = _openSeq;
        var pane = _virtualEditor;
        var viewing = !_viewMode;
        _viewTransitionInProgress = true;
        EndReturnFocus();
        UpdateEditorActions();
        UpdateSearchAvailability();
        try
        {
            if (pane is not null)
                await EditorModeTransition.PrepareAsync(_viewMode, viewing,
                    async value => { await pane.OptionsAsync(new { readOnly = value }); },
                    async () => { await CaptureVirtualSnapshotAsync(false); },
                    () => !_contentReleased && seq == _openSeq && ReferenceEquals(pane, _virtualEditor),
                    ex => pane.MarkFailed("Editing could not resume. " + ex.Message));
            if (_contentReleased || seq != _openSeq || !ReferenceEquals(pane, _virtualEditor)) return;
            if (viewing) EnterViewMode(); else ExitViewMode();
            RefreshActiveEditorSurface();
            if (!viewing)
            {
                TryOpenVirtualEditor();
                FocusEditorForEditing();
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { await ShowMessageAsync("Could not switch view", ex.Message); }
        finally
        {
            _viewTransitionInProgress = false;
            UpdateEditorActions();
            UpdateSearchAvailability();
        }
    }

    private void HandleVirtualFailure(VirtualEditorPane pane)
    {
        if (!ReferenceEquals(pane, _virtualEditor) || _contentReleased) return;
        CloseSplitPreview();
        HideEditorLoading();
        if (!pane.HasAcceptedEdits && !pane.HasActivated)
        {
            ReturnToNativeAfterInitialFailure(pane);
            return;
        }
        CancelReadyFocus();
        SetDirty(true);
        UpdateSearchAvailability();
        UpdateViewToggle();
        UpdatePrintButton();
        UpdateEditorActions();
        FileNameText.Text = "Editor unavailable — recover the received text to continue.";
        if (_recoverEditorButton is null)
        {
            _recoverEditorButton = new Button
            {
                Content = "Recover received text", HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _recoverEditorButton.Click += OnRecoverEditorClick;
            RootGrid.Children.Add(_recoverEditorButton);
        }
    }

    private void ReturnToNativeAfterInitialFailure(VirtualEditorPane pane)
    {
        if (!ReferenceEquals(pane, _virtualEditor) || _contentReleased || pane.HasAcceptedEdits || pane.HasActivated) return;
        var seq = _openSeq;
        var deferredText = ReferenceEquals(pane, _nativeInitialTextDeferredFor) ? pane.Buffer.Text : null;
        var stamp = _documentSession.DiskStamp;
        CloseVirtualEditor(keepReadyFocus: true);
        if (_contentReleased || seq != _openSeq || _virtualEditor is not null) return;
        _nativeRecovery = true;
        if (deferredText is not null)
        {
            // 초기화 전에만 허용한다. 활성화 이후의 실패는 명시적 복구와 기존 baseline을 유지한다.
            _loadingText = true;
            try { SetEditorText(deferredText); }
            finally { _loadingText = false; }
            if (_contentReleased || seq != _openSeq || _virtualEditor is not null) return;
            _textSnapshot = null;
            _documentSession.Reset(NormalizeNewlines(EditorText, _performance?.Data), stamp);
            _dirtyTimer?.Stop();
            SetDirty(false);
            if (_contentReleased || seq != _openSeq || _virtualEditor is not null) return;
            SearchDocumentReady();
        }
        // 원래 네이티브에서 시작한 문서는 본문을 재대입하지 않아 그 Undo 기록을 보존한다.
        if (_contentReleased || seq != _openSeq || _virtualEditor is not null) return;
        RefreshActiveEditorSurface();
        _decor.Invalidate();
        UpdateTextPosition();
        CompleteReadyFocus();
    }

    private async void OnRecoverEditorClick(object sender, RoutedEventArgs args)
    {
        if (_recoveryInProgress) return;
        _recoveryInProgress = true;
        if (_recoverEditorButton is { } button) button.IsEnabled = false;
        try { await RecoverVirtualEditorAsync(); }
        catch (Exception) { /* 다른 대화상자가 열려 있으면 복구 버튼으로 다시 시도할 수 있다. */ }
        finally
        {
            _recoveryInProgress = false;
            if (_recoverEditorButton is { } recovery) recovery.IsEnabled = true;
        }
    }

    private async Task RecoverVirtualEditorAsync()
    {
        if (_virtualEditor is not { IsFailed: true } pane || XamlRoot is null ||
            _documentSession.IsSaving || _virtualCloseInProgress || _virtualSaveBarrierInProgress || _viewTransitionInProgress) return;
        var seq = _openSeq;
        var dialog = new ContentDialog
        {
            Title = "Recover received text?",
            Content = "Continue editing the latest text received before the editor stopped. The last pending input may be missing. Undo history will be reset. Nothing will be saved until you choose Save.",
            PrimaryButtonText = "Recover", CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close, XamlRoot = XamlRoot
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || _contentReleased || seq != _openSeq ||
            !ReferenceEquals(pane, _virtualEditor)) return;
        var text = pane.Buffer.Text;
        CloseVirtualEditor();
        _nativeRecovery = true;
        ResetRenderState(_renderEligible);
        _loadingText = true;
        try { SetEditorText(text); }
        finally { _loadingText = false; }
        _textSnapshot = null;
        _textRevision++;
        ResetChangeTracking();
        RecomputeDirty();
        if (_dirty) TrackEdit(_documentSession.BaselineText, NormalizeNewlines(EditorText));
        ClearHtmlFallbackNotice();
        FileNameText.Text = _path is { } path ? Path.GetFileName(path) : UntitledDisplayName;
        RefreshActiveEditorSurface();
        SearchDocumentReady();
        FocusEditorForEditing();
    }

    public void ReleaseContent()
    {
        if (_contentReleased) return;
        _contentReleased = true;
        CloseSplitPreview();
        _draftTimer?.Stop();
        _worker?.Post(ReleaseDraft);
        CloseVirtualEditor();
        _openSeq++;
        _renderSeq++;
        _documentSession.Reset(_documentSession.BaselineText, _documentSession.DiskStamp);
        SuspendTextSearch();
        PdfFindBar.SetSource(null);
        _pdfPane?.Clear();
        _worker?.Dispose();
        _worker = null;
        _dirtyTimer?.Stop();
        _performance?.Dispose();
        _performance = null;
        EditorDecorDiagnostics.Changed -= ApplyEditorDecorDiagnostics;
        _decor.Suspend();
        FlushPendingZoomApply();
        _renderSettleTimer?.Stop();
        _zoomSaveTimer?.Stop();
        FlushZoomSave();
        if (_pendingApplyHandler is { } handler)
        {
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= handler;
            _pendingApplyHandler = null;
        }
        StopRenderAppendLoop();
        CloseHtmlPane();
    }

    private void HideEditorLoading()
    {
        EditorLoading.Visibility = Visibility.Collapsed;
        EditorExcerpt.Text = string.Empty;
    }

    private void CloseVirtualEditor(bool keepReadyFocus = false)
    {
        if (!keepReadyFocus) CancelReadyFocus();
        _nativeInitialTextDeferredFor = null;
        if (_virtualEditor is not { } pane) return;
        StopEditorActivation();
        _searchSelectionRequests.Cancel();
        UnsubscribeVirtualAppearance();
        _virtualVisualQueued = false;
        _virtualEditor = null;
        _closeAttempt = null;
        HideEditorLoading();
        TextSurface.Children.Remove(pane);
        pane.Close();
        _textSnapshot = null;
        _editorComposing = false;
        if (_recoverEditorButton is { } recovery)
        {
            recovery.Click -= OnRecoverEditorClick;
            RootGrid.Children.Remove(recovery);
            _recoverEditorButton = null;
        }
    }

    private async Task<EditorSnapshot?> CaptureVirtualSnapshotAsync(bool freeze)
    {
        if (_virtualEditor is not { } pane) return null;
        var seq = _openSeq;
        var snapshot = await pane.SnapshotAsync(freeze);
        if (seq != _openSeq || !ReferenceEquals(pane, _virtualEditor))
            throw new OperationCanceledException("The document changed while waiting for the editor.");
        RecomputeDirty();
        return snapshot;
    }

    private async Task<bool> ConfirmVirtualCloseAsync()
    {
        if (_virtualCloseInProgress || _virtualSaveBarrierInProgress || _viewTransitionInProgress || _documentSession.IsSaving) return false;
        var pane = _virtualEditor;
        if (pane is null) return false;
        var attempt = _closeAttempt is { Started: false } pending && ReferenceEquals(pending.Pane, pane)
            ? pending : new CloseAttempt(pane);
        attempt.Started = true;
        _closeAttempt = attempt;
        _virtualCloseInProgress = true;
        EndReturnFocus();
        var accepted = false;
        try
        {
            // 깨끗한 문서도 먼저 브라우저 입력을 잠그고 앞선 입력 메시지까지 확정한다.
            await CaptureVirtualSnapshotAsync(freeze: true);
            attempt.FreezeOwner = pane.FreezeOwner;
            if (!_dirty) return accepted = await ConfirmDraftRemovalAsync();
            return accepted = await ConfirmCloseCoreAsync();
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex) { await ShowMessageAsync("Could not close document", ex.Message); return false; }
        finally
        {
            if (!accepted && ReferenceEquals(pane, _virtualEditor))
            {
                try { if (attempt.FreezeOwner is { } owner) await pane.ReleaseFreezeAsync(owner); }
                catch (Exception ex) { await ShowMessageAsync("Could not resume editing", ex.Message); }
            }
            _virtualCloseInProgress = false;
        }
    }

    public Func<Task> CaptureCloseCancellation()
    {
        var seq = _openSeq;
        var pane = _virtualEditor;
        var attempt = pane is null ? null : new CloseAttempt(pane);
        _closeAttempt = attempt;
        return async () =>
        {
            if (!_contentReleased && seq == _openSeq && _dirty) ScheduleDraft();
            if (attempt is null || !ReferenceEquals(attempt.Pane, _virtualEditor) || attempt.FreezeOwner is not { } owner) return;
            try { await attempt.Pane.ReleaseFreezeAsync(owner); }
            catch (Exception ex) { await ShowMessageAsync("Could not resume editing", ex.Message); }
        };
    }
}
