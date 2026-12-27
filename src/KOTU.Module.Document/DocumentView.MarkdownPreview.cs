using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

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
            ClearRenderStack(); // 전체 보기 때 남은 판은 새 분할의 이전 스크롤 위치가 아니다.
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
        ClearRenderStack();
        Grid.SetColumn(RenderPane, 0);
        PreviewColumn.Width = new GridLength(0);
    }

    private void CancelSplitRefresh()
    {
        if (!_splitPreview) return;
        CancelMarkdownEdge();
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
            var (blocks, parts) = await Worker.Run(_ =>
            {
                var parsed = MarkdownParser.ParsePreview(text, token);
                return (parsed, parsed is null ? null : MarkdownRenderBatch.Windowed(parsed));
            }, token);
            if (!Current()) return;
            if (blocks is null)
            {
                ApplyPlainTextFallback("Live preview paused. Switch to view mode for this complex document.");
                return;
            }

            if (parts is not null)
            {
                PublishWindowedMarkdown(parts, text, seq);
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
        BeginMarkdownPublication();
        RenderStack.Children.Add(staging);
    }

    private void BeginMarkdownPublication()
    {
        // 파싱 중 사용자가 움직였을 수 있으므로 교체 직전의 위치만 본다.
        var startAtTop = _splitPreview && (RenderStack.Children.Count == 0 || RenderPane.VerticalOffset <= 0.5);
        ClearRenderStack();
        if (startAtTop) RequestMarkdownEdge(end: false);
    }

    private sealed record MarkdownWindow(ItemsRepeater Rows, IReadOnlyList<MarkdownRenderBatch.Part> Parts,
        string Source, int Sequence);

    private MarkdownWindow? _markdownWindow;

    private void ClearRenderStack()
    {
        CancelMarkdownEdge();
        if (_markdownWindow is { } window)
        {
            _markdownWindow = null;
            window.Rows.ElementPrepared -= PrepareMarkdownPart;
            window.Rows.ElementClearing -= ClearMarkdownPart;
            RenderPane.ClearValue(ScrollViewer.VerticalAnchorRatioProperty);
        }
        RenderStack.Children.Clear();
    }

    private void PublishWindowedMarkdown(IReadOnlyList<MarkdownRenderBatch.Part> parts, string text, int seq)
    {
        var rows = new ItemsRepeater
        {
            Layout = new StackLayout { Orientation = Orientation.Vertical },
            VerticalCacheLength = 1,
            ItemTemplate = (DataTemplate)Resources["MarkdownPartTemplate"],
        };
        BeginMarkdownPublication();
        _markdownWindow = new(rows, parts, text, seq);
        RenderPane.VerticalAnchorRatio = 0.5;
        rows.ElementPrepared += PrepareMarkdownPart;
        rows.ElementClearing += ClearMarkdownPart;
        rows.ItemsSource = parts;
        RenderStack.Children.Add(rows);
    }

    private static void ClearMarkdownPart(object sender, ItemsRepeaterElementClearingEventArgs args)
    {
        if (args.Element is StackPanel host) host.Children.Clear();
    }

    private void PrepareMarkdownPart(object sender, ItemsRepeaterElementPreparedEventArgs args)
    {
        if (_markdownWindow is not { } window || !ReferenceEquals(window.Rows, sender)) return;
        try
        {
            var host = (StackPanel)args.Element;
            host.Children.Clear();
            host.Children.Add(MarkdownRenderer.BuildPart(window.Parts[args.Index]));
        }
        catch (Exception)
        {
            // 측정 도중 부모를 바꾸지 않는다. 새 본문·분할 수정본에 과거 폴백이 끼지 않게 한다.
            DispatcherQueue.TryEnqueue(() =>
            {
                if (ReferenceEquals(_markdownWindow, window) && window.Sequence == _renderSeq && IsLoaded && !_contentReleased)
                    ApplyPlainTextFallback(window.Source);
            });
        }
    }

    // 가상 목록의 마지막 행을 실제로 배치한 뒤 스크롤 범위가 다시 달라질 수 있다.
    // 한 번만 최종 범위를 확인한다. 새 탐색·포인터 입력은 이전 명령보다 우선한다.
    private DispatcherTimer? _markdownEdgeTimer;
    private (int Document, int Sequence, bool End)? _markdownEdge;

    private void CancelMarkdownEdge()
    {
        _markdownEdgeTimer?.Stop();
        _markdownEdge = null;
    }

    private void RequestMarkdownEdge(bool end, bool waitForZoom = false)
    {
        _markdownEdgeTimer?.Stop();
        _markdownEdge = (_openSeq, _renderSeq, end);
        if (waitForZoom) return;
        if (_markdownEdgeTimer is null)
        {
            _markdownEdgeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
            _markdownEdgeTimer.Tick += (_, _) =>
            {
                var pending = _markdownEdge;
                CancelMarkdownEdge();
                if (pending is not { } edge || edge.Document != _openSeq || edge.Sequence != _renderSeq ||
                    !IsLoaded || _contentReleased || (!_renderMode && !_splitPreview) ||
                    RenderPane.Visibility != Visibility.Visible || RenderPane.ViewportHeight <= 0) return;
                var target = edge.End ? RenderPane.ScrollableHeight : 0;
                if (Math.Abs(RenderPane.VerticalOffset - target) > 0.5)
                    RenderPane.ChangeView(null, target, null, disableAnimation: true);
            };
        }
        _markdownEdgeTimer.Start();
    }

    private bool TryHandleMarkdownKey(VirtualKey key)
    {
        if (key is not (VirtualKey.Up or VirtualKey.Down or VirtualKey.PageUp or VirtualKey.PageDown or
            VirtualKey.Home or VirtualKey.End or VirtualKey.Number0 or VirtualKey.NumberPad0)) return false;
        if ((!_renderMode && !_splitPreview) || RenderPane.Visibility != Visibility.Visible ||
            XamlRoot is not { } root || _searchFlyoutOpen || _editorComposing) return false;
        if (FocusManager.GetFocusedElement(root) is not UIElement focused) return false;
        if (!(_renderMode && ReferenceEquals(focused, this)) && !IsWithinSearchElement(focused, RenderPane)) return false;
        if (key is (VirtualKey.Number0 or VirtualKey.NumberPad0) && IsKeyDown(VirtualKey.Control) &&
            !IsKeyDown(VirtualKey.Shift) && !IsKeyDown(VirtualKey.Menu) &&
            !IsKeyDown(VirtualKey.LeftWindows) && !IsKeyDown(VirtualKey.RightWindows))
        {
            SetZoom(DefaultZoomPercent);
            return true;
        }
        if (IsModifierDown() || RenderPane.ViewportHeight <= 0 || RenderPane.ScrollableHeight <= 0) return false;
        var top = RenderPane.VerticalOffset;
        var page = RenderPane.ViewportHeight * 0.9;
        var target = key switch
        {
            VirtualKey.Up => top - 40,
            VirtualKey.Down => top + 40,
            VirtualKey.PageUp => top - page,
            VirtualKey.PageDown => top + page,
            VirtualKey.Home => 0,
            VirtualKey.End => RenderPane.ScrollableHeight,
            _ => double.NaN,
        };
        if (double.IsNaN(target)) return false;
        CancelMarkdownEdge();
        if (_markdownWindow is { } window && key is (VirtualKey.Home or VirtualKey.End))
        {
            // 가상 목록의 끝은 현재 추정 높이가 아니라 마지막 항목으로 지정한다.
            var last = key == VirtualKey.End;
            try
            {
                var row = window.Rows.GetOrCreateElement(last ? window.Parts.Count - 1 : 0);
                row.StartBringIntoView(new BringIntoViewOptions
                {
                    AnimationDesired = false,
                    VerticalAlignmentRatio = last ? 1 : 0,
                    VerticalOffset = (last ? -RenderStack.Padding.Bottom : RenderStack.Padding.Top) * RenderPane.ZoomFactor,
                });
                RequestMarkdownEdge(last);
                return true;
            }
            catch (Exception) { /* 실체화할 수 없는 배치 전환 중에는 현재 스크롤 범위를 사용한다. */ }
        }
        RenderPane.ChangeView(null, Math.Clamp(target, 0, RenderPane.ScrollableHeight), null, true);
        return true;
    }
}
