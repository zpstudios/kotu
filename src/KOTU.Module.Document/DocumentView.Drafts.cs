using KOTU.Core.Content;
using KOTU.Core.Integration;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KOTU.Module.Document;

public sealed partial class DocumentView
{
    // 본문과 잠금의 디스크 작업은 기존 문서 워커 FIFO 한 곳에 넣는다.
    // 저장/버리기 뒤 이전 쓰기가 완료되더라도 같은 큐의 삭제가 항상 그 뒤다.
    private TextDraft? _ownedDraft; // 워커만 접근
    private DispatcherTimer? _draftTimer;
    private long _draftFirstEdit;
    private bool _draftPending, _draftDialog, _draftError, _draftCleanupFailed, _hasAvailableDrafts;
    private string? _recoveredName;
    private Task<bool> _draftCleanup = Task.FromResult(true);

    private void ScheduleDraft()
    {
        if (_contentReleased || DistributionPolicy.IsStandalone || _truncated || _capped ||
            (_path is null && !_untitled)) return;
        if (_draftTimer is null)
        {
            _draftTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
            _draftTimer.Tick += WriteDraft;
        }
        if (!_draftTimer.IsEnabled) _draftFirstEdit = Environment.TickCount64;
        else if (Environment.TickCount64 - _draftFirstEdit >= 8000) return;
        _draftTimer.Stop();
        _draftTimer.Start();
    }

    private async void WriteDraft(object? sender, object args)
    {
        if (_draftTimer is not { IsEnabled: true }) return;
        if (_contentReleased || !_dirty) { _draftTimer?.Stop(); return; }
        if (_editorComposing) return;
        _draftTimer?.Stop();
        var name = _recoveredName ?? (_path is null ? UntitledDisplayName : Path.GetFileName(_path));
        _draftPending = true;
        var seq = _openSeq;
        try
        {
            if (_virtualEditor is { } pane && pane.Buffer.Length > TextDraft.MaxChars)
                throw new InvalidDataException();
            var text = EditorText;
            await Worker.Run(_ =>
            {
                var normalized = NormalizeNewlines(text);
                (_ownedDraft ??= TextDraft.Create()).Write(name, normalized);
            });
            if (!_contentReleased && seq == _openSeq && _draftPending) SetDraftError(false);
        }
        catch (Exception)
        {
            if (!_contentReleased && seq == _openSeq && _draftPending) SetDraftError(true);
        }
    }

    private void ClearDraft()
    {
        _draftTimer?.Stop();
        if (!_draftPending || _contentReleased) return;
        _draftPending = false;
        _draftCleanup = DeleteOwnedDraftAsync();
    }

    private async Task<bool> DeleteOwnedDraftAsync()
    {
        try
        {
            await Worker.Run(_ =>
            {
                _ownedDraft?.Discard();
                _ownedDraft = null;
            });
            _draftCleanupFailed = false;
            if (!_contentReleased) SetDraftError(false);
            return true;
        }
        catch (Exception)
        {
            _draftPending = true;
            _draftCleanupFailed = true;
            if (!_contentReleased) SetDraftError(true);
            return false;
        }
    }

    private async Task<bool> ConfirmDraftRemovalAsync()
    {
        var seq = _openSeq;
        var revision = _textRevision;
        ClearDraft();
        if (!await _draftCleanup)
        {
            await ShowMessageAsync("Could not remove draft", "Check your local storage and try again.");
            return false;
        }
        return !_contentReleased && seq == _openSeq && revision == _textRevision;
    }

    private void ReleaseDraft()
    {
        _ownedDraft?.Dispose();
        _ownedDraft = null;
    }

    private void SetDraftError(bool failed)
    {
        _draftError = failed;
        DraftButton.Content = failed ? "Draft error" : "Recover";
        DraftButton.Visibility = failed || _hasAvailableDrafts ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void RefreshDrafts()
    {
        if (_contentReleased || _draftDialog) return;
        try
        {
            var available = await Worker.Run(_ => TextDraft.HasAvailable());
            if (_contentReleased || _draftDialog) return;
            _hasAvailableDrafts = available;
            SetDraftError(_draftPending && _draftError);
        }
        catch (Exception) { if (!_contentReleased) SetDraftError(true); }
    }

    private bool CanRecoverDraft => !_contentReleased && _openSeq == 0 && !_untitled &&
        _path is null && _shownPath is null && !_documentSession.IsSaving && XamlRoot is not null;

    private async void OnDraftClick(object sender, RoutedEventArgs args)
    {
        if (_contentReleased || _draftDialog || XamlRoot is null || _documentSession.IsSaving) return;
        _draftDialog = true;
        try
        {
            if (_draftError)
            {
                await ShowMessageAsync("Recovery storage unavailable",
                    "Save your work manually. Drafts are limited to 1,048,576 characters. Check your local storage and permissions.");
                return;
            }
            if (!CanRecoverDraft)
            {
                await ShowMessageAsync("Unsaved drafts available",
                    "Open Document from the Start menu without a file, then choose Recover on the bottom bar.");
                return;
            }
            var drafts = await Worker.Run(_ => TextDraft.ListAvailable());
            if (!CanRecoverDraft || drafts.Count == 0) return;
            var picker = new ComboBox { Header = "Unsaved draft", HorizontalAlignment = HorizontalAlignment.Stretch };
            foreach (var entry in drafts)
                picker.Items.Add($"{entry.SavedUtc.ToLocalTime():g} · {entry.Name} · {entry.Length:N0} chars");
            picker.SelectedIndex = 0;
            var panel = new StackPanel { Spacing = 12 };
            panel.Children.Add(picker);
            panel.Children.Add(new TextBlock
            {
                Text = "Recover opens an untitled copy. Choose a new location when saving. The last few edits may be missing.",
                TextWrapping = TextWrapping.Wrap
            });
            var choice = await new ContentDialog
            {
                XamlRoot = XamlRoot, Title = "Recover unsaved text", Content = panel,
                PrimaryButtonText = "Recover", SecondaryButtonText = "Discard…", CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close
            }.ShowAsync();
            if (choice == ContentDialogResult.None || !CanRecoverDraft || picker.SelectedIndex < 0) return;
            var selected = drafts[picker.SelectedIndex];
            if (choice == ContentDialogResult.Secondary)
            {
                var confirmation = await new ContentDialog
                {
                    XamlRoot = XamlRoot, Title = "Discard draft?",
                    Content = $"Permanently delete the draft of {selected.Name} from {selected.SavedUtc.ToLocalTime():g}?",
                    PrimaryButtonText = "Discard", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
                }.ShowAsync();
                if (confirmation != ContentDialogResult.Primary || !CanRecoverDraft) return;
                await Worker.Run(_ =>
                {
                    using var draft = TextDraft.Open(selected).Draft;
                    draft.Discard();
                });
                return;
            }
            var text = await Worker.Run(_ =>
            {
                var opened = TextDraft.Open(selected);
                _ownedDraft = opened.Draft;
                return opened.Text;
            });
            if (!CanRecoverDraft) { _worker?.Post(ReleaseDraft); return; }
            // 네이티브 대입이 내용을 바꾸면 원래 복구본은 계속 보존한다.
            _loadingText = true;
            try
            {
                SetEditorText(text);
                _textSnapshot = null;
                if (NormalizeNewlines(EditorText) != text) throw new InvalidDataException();
            }
            finally { _loadingText = false; }
            _draftPending = true;
            StartUntitled(selected.Name);
        }
        catch (Exception)
        {
            if (!_draftPending && !_contentReleased) _worker?.Post(ReleaseDraft);
            if (!_contentReleased)
                try { await ShowMessageAsync("Draft unavailable", "The draft may be in use, changed, or unreadable."); }
                catch (Exception) { /* 다른 대화상자와 겹치면 목록을 새로 고친다. */ }
        }
        finally
        {
            _draftDialog = false;
            if (!_contentReleased) RefreshDrafts();
        }
    }
}
