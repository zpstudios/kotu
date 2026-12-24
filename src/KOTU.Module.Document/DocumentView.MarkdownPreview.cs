using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KOTU.Module.Document;

public sealed partial class DocumentView
{
    // 분할은 편집기의 배치다. 읽기 전용 전환과 인쇄 모델은 전체 보기만 소유한다.
    private bool _splitPreview;
    private CancellationTokenSource? _splitRefresh;

    private void UpdateSplitButton()
    {
        SplitPreviewButton.Visibility = _renderEligible && !_viewMode && !_contentReleased
            ? Visibility.Visible : Visibility.Collapsed;
        SplitPreviewButton.IsEnabled = CanToggleViewMode && IsActiveEditorAvailable;
        SplitPreviewButton.Content = _splitPreview ? "Single" : "Split";
        ToolTipService.SetToolTip(SplitPreviewButton, _splitPreview
            ? "Hide live Markdown preview" : "Show live Markdown preview");
    }

    private void OnSplitPreviewClick(object sender, RoutedEventArgs args)
    {
        if (!_renderEligible || _viewMode || !CanToggleViewMode || !IsActiveEditorAvailable ||
            _editorComposing || _virtualEditor?.Buffer.IsComposing == true) return;
        if (_splitPreview) CloseSplitPreview();
        else
        {
            _splitPreview = true;
            PreviewColumn.Width = new GridLength(1, GridUnitType.Star);
            Grid.SetColumn(RenderPane, 1);
            PreviewDivider.Visibility = Visibility.Visible;
            RenderPane.Visibility = Visibility.Visible;
            SettleRenderZoom();
            QueueSplitPreview(immediate: true);
        }
        UpdateSplitButton();
        FocusEditorForEditing();
    }

    private void CloseSplitPreview()
    {
        if (!_splitPreview) return;
        CancelSplitRefresh();
        _splitPreview = false;
        RenderPane.Visibility = PreviewDivider.Visibility = Visibility.Collapsed;
        RenderStack.Children.Clear();
        Grid.SetColumn(RenderPane, 0);
        PreviewColumn.Width = new GridLength(0);
    }

    private void CancelSplitRefresh()
    {
        if (!_splitPreview) return;
        _renderSeq++;
        _splitRefresh?.Cancel();
        StopRenderAppendLoop();
    }

    private async void QueueSplitPreview(bool immediate = false)
    {
        if (!_splitPreview) return;
        CancelSplitRefresh();
        var seq = _renderSeq;
        var document = _openSeq;
        var revision = _textRevision;
        bool Current() => _splitPreview && _renderEligible && !_viewMode && !_contentReleased && IsLoaded &&
            document == _openSeq && revision == _textRevision && seq == _renderSeq &&
            !_editorComposing && _virtualEditor?.Buffer.IsComposing != true;
        if (!Current()) return;

        using var refresh = _splitRefresh = new CancellationTokenSource();
        var token = refresh.Token;
        try
        {
            // 키 입력마다 관리 버퍼 전체를 복사하지 않는다.
            if (!immediate) await Task.Delay(250, token);
            if (!Current()) return;
            if (_virtualEditor?.Buffer.Length > LargeDocumentChars || EditorText.Length > LargeDocumentChars)
            {
                ApplyPlainTextFallback("Live preview paused. The document exceeds the preview size limit.");
                return;
            }
            var text = EditorText;
            var blocks = await Worker.Run(_ => MarkdownParser.ParsePreview(text, token), token);
            if (!Current()) return;
            if (blocks is null)
            {
                ApplyPlainTextFallback("Live preview paused. Switch to view mode for this complex document.");
                return;
            }

            // 조립 중에는 직전 결과와 스크롤을 유지한다. 완성한 최신 판만 한 번에 교체한다.
            var staging = new StackPanel();
            var first = MarkdownRenderBatch.Count(blocks, 0, RenderChunkBlocks);
            MarkdownRenderer.AppendRange(staging, blocks, 0, first);
            if (first == blocks.Count) PublishSplitPreview(staging);
            else StartRenderAppendLoop(seq, blocks, first, text, staging);
        }
        catch (OperationCanceledException) { }
        catch (Exception)
        {
            if (Current()) ApplyPlainTextFallback("Live preview unavailable. Edit the text to retry.");
        }
        finally
        {
            if (ReferenceEquals(_splitRefresh, refresh)) _splitRefresh = null;
        }
    }

    private void PublishSplitPreview(StackPanel staging)
    {
        RenderStack.Children.Clear();
        RenderStack.Children.Add(staging);
    }
}
