using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Color = Windows.UI.Color;

namespace KOTU.Module.Document;

internal sealed partial class EditorDecor
{
    private readonly List<TextBlock> _inkRuns = [];
    private ScrollContentPresenter? _inkPresenter;
    private object? _priorForeground;
    private SolidColorBrush? _transparentInk;
    private SolidColorBrush? _selectionBackground;
    private int _inkUsed;

    // 본문이 상속하는 브러시 자체를 교체해야 포커스 변경 없이 글자 서식이 갱신된다.
    // 포커스 상태를 반영하는 ScrollViewer 아래에서만 재정의해 편집기 테마와 장식은 그대로 둔다.
    private bool HideNativeInk()
    {
        if (_inkPresenter is not null) return true;
        if (_scroll is not { } scroll) return false;
        var presenter = scroll.Content is DependencyObject child
            ? VisualTreeHelper.GetParent(child) as ScrollContentPresenter : null;
        presenter ??= FindDescendant<ScrollContentPresenter>(scroll);
        if (presenter is null) return false;

        var prior = presenter.ReadLocalValue(ContentPresenter.ForegroundProperty);
        if (prior is not null and not Brush && !ReferenceEquals(prior, DependencyProperty.UnsetValue))
            return false; // 다른 템플릿의 바인딩을 덮어쓰지 않는다.
        _priorForeground = prior;
        _transparentInk = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));
        _inkPresenter = presenter;
        presenter.Foreground = _transparentInk;
        return true;
    }

    private void ClearViewportInk()
    {
        HideUnusedInk(0);
        if (_inkPresenter is not { } presenter) return;
        if (ReferenceEquals(presenter.ReadLocalValue(ContentPresenter.ForegroundProperty), _transparentInk))
        {
            if (ReferenceEquals(_priorForeground, DependencyProperty.UnsetValue))
                presenter.ClearValue(ContentPresenter.ForegroundProperty);
            else
                presenter.SetValue(ContentPresenter.ForegroundProperty, _priorForeground!);
        }
        _inkPresenter = null;
        _priorForeground = null;
        _transparentInk = null;
    }

    private void HideUnusedInk(int count)
    {
        while (_inkUsed > count)
        {
            var old = _inkRuns[--_inkUsed];
            old.Visibility = Visibility.Collapsed;
            old.TextHighlighters.Clear();
            old.Text = string.Empty;
        }
    }

    private TextBlock InkBlock(int index)
    {
        if (index == _inkRuns.Count)
        {
            var block = new TextBlock
            {
                IsHitTestVisible = false,
                IsTextSelectionEnabled = false,
                TextWrapping = TextWrapping.NoWrap,
                Foreground = _brush,
                FontFamily = _editor.FontFamily,
                FontWeight = _editor.FontWeight,
                FontStyle = _editor.FontStyle,
                FontStretch = _editor.FontStretch,
                CharacterSpacing = _editor.CharacterSpacing,
                IsTextScaleFactorEnabled = _editor.IsTextScaleFactorEnabled,
                Language = _editor.Language,
            };
            AutomationProperties.SetAccessibilityView(block, AccessibilityView.Raw);
            _canvas.Children.Add(block);
            _inkRuns.Add(block);
        }
        _inkUsed = Math.Max(_inkUsed, index + 1);
        return _inkRuns[index];
    }

    private SolidColorBrush SelectionBackground()
    {
        // 포커스 유무와 관계없이 EditorBox는 같은 테마 선택색을 쓴다.
        // Light에서 네이티브 선택 글자가 남아도 이 범위만 불투명하게 덮는다.
        var brush = _editor.SelectionHighlightColor ?? _editor.SelectionHighlightColorWhenNotFocused
            ?? (SolidColorBrush)Application.Current.Resources["TextControlSelectionHighlightColor"];
        var color = brush.Color;
        color.A = 255;
        if (_selectionBackground is null || !_selectionBackground.Color.Equals(color))
            _selectionBackground = new SolidColorBrush(color);
        return _selectionBackground;
    }

    private void DrawViewportInk(string text, int first, double height)
    {
        try
        {
            var padding = _editor.Padding;
            var selected = _editor.SelectionStart;
            var selectionEnd = selected + _editor.SelectionLength;
            var size = _editor.FontSize;
            var used = 0;

            bool DrawRun(int offset, int length)
            {
                // 탭 폭과 랩 시작점은 자체 추측하지 않고 해당 문자 앞의 캐럿 좌표를 쓴다.
                var rect = RectOf(offset);
                if (rect.Height <= 0 || !double.IsFinite(rect.X) || !double.IsFinite(rect.Y)) return false;
                var block = InkBlock(used++);
                block.FontSize = size;
                block.TextHighlighters.Clear();
                if (!text.AsSpan(offset, length).SequenceEqual(block.Text.AsSpan()))
                    block.Text = text.Substring(offset, length);
                var from = Math.Max(selected, offset);
                var to = Math.Min(selectionEnd, offset + length);
                if (from < to && _editor.Resources["EditorSelectionInk"] is SolidColorBrush foreground)
                {
                    var highlight = new TextHighlighter
                    {
                        Background = SelectionBackground(),
                        Foreground = foreground,
                    };
                    highlight.Ranges.Add(new TextRange { StartIndex = from - offset, Length = to - from });
                    block.TextHighlighters.Add(highlight);
                }
                Canvas.SetLeft(block, rect.X);
                Canvas.SetTop(block, rect.Y);
                block.Visibility = Visibility.Visible;
                return true;
            }

            if (EditorViewportInk.TryDraw(text, first, padding.Top, height - padding.Bottom,
                YEpsilon, MaxLines, _topProvider, DrawRun) && used > 0 && HideNativeInk())
            {
                HideUnusedInk(used);
                return;
            }
        }
        catch (Exception) { /* 일시적인 레이아웃 실패는 본문·기존 장식을 중단시키지 않는다. */ }
        ClearViewportInk();
    }
}
