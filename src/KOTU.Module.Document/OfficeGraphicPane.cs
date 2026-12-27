using KOTU.DocumentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace KOTU.Module.Document;

/// <summary>한 번에 한 쪽만 네이티브 도형으로 표시한다. 파일·XML·외부 리소스를 받지 않는다.</summary>
internal sealed class OfficeGraphicPane(ContentControl host, IReadOnlyList<OfficeGraphicPage> pages) : IOfficePageNavigation
{
    private readonly Viewbox _view = new() { Stretch = Stretch.Uniform };
    private readonly ScrollViewer _scroll = new()
    {
        HorizontalScrollMode = ScrollMode.Enabled, VerticalScrollMode = ScrollMode.Enabled,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
    };
    private FrameworkElement? _overlay;
    private bool _closed;
    private bool _failed;
    private bool _opened;
    private (int Page, PdfFitMode Fit, double Width, double Height, double Visible)? _fitViewport;
    public event Action? Failed;
    public event Action? StateChanged;
    public int PageCount => pages.Count;
    public int PageIndex { get; private set; }
    public bool IsPagePending => false;
    public PdfFitMode FitMode { get; private set; } = PdfFitMode.Contain;

    internal void Open()
    {
        if (_opened || _closed) return;
        _opened = true;
        host.LayoutUpdated += UpdateViewport;
        if (_view.Child is not null) return;
        _scroll.Content = _view;
        host.Content = _scroll;
        Show(0);
    }

    internal void Suspend()
    {
        if (!_opened) return;
        host.LayoutUpdated -= UpdateViewport;
        _opened = false;
    }

    internal void Close()
    {
        _closed = true;
        Suspend();
        host.Content = null;
        _view.Child = null;
    }

    internal void SetBottomOverlay(object overlay) => _overlay = overlay as FrameworkElement;
    internal void Focus() => _scroll.Focus(FocusState.Programmatic);
    public void MovePage(int step) => Show(PageIndex + step);
    public void ReapplyFit() => ApplyFit(FitMode);

    public void ApplyFit(PdfFitMode mode)
    {
        if (_closed || _failed) return;
        FitMode = mode;
        UpdateViewport(null, EventArgs.Empty);
        if (_scroll.IsLoaded) _scroll.ChangeView(0, 0, null, true);
        StateChanged?.Invoke();
    }

    private void UpdateViewport(object? sender, object args)
    {
        if (_closed || _failed || host.Visibility != Visibility.Visible || host.ActualWidth <= 0 || host.ActualHeight <= 0) return;
        try
        {
            // 하단 바의 겹침은 호스트 크기 변화 없이 바뀔 수 있다. PDF와 같이 입력 변경 때만 맞춘다.
            var height = PageViewport.VisibleHeight(host, host.ActualWidth, host.ActualHeight, _overlay);
            var viewport = (PageIndex, FitMode, host.ActualWidth, host.ActualHeight, height);
            if (_fitViewport == viewport) return;
            _fitViewport = viewport;
            var page = pages[PageIndex];
            var bottom = host.ActualHeight - height;
            if (Math.Abs(_scroll.Margin.Bottom - bottom) > .01) _scroll.Margin = new Thickness(0, 0, 0, bottom);
            var scale = PdfFitGeometry.Zoom(host.ActualWidth, height, page.Width, page.Height, page.Width, FitMode, .02, 8);
            var w = (page.Width + PdfFitGeometry.PageFrameExtent) * scale;
            var h = (page.Height + PdfFitGeometry.PageFrameExtent) * scale;
            if (double.IsNaN(_view.Width) || Math.Abs(_view.Width - w) > .01) _view.Width = w;
            if (double.IsNaN(_view.Height) || Math.Abs(_view.Height - h) > .01) _view.Height = h;
        }
        catch { Fail(); }
    }

    private void Show(int index)
    {
        if (_closed || _failed || index < 0 || index >= PageCount) return;
        try
        {
            var page = pages[index];
            var canvas = new Canvas { Width = page.Width, Height = page.Height, Background = Brush(255, 255, 255) };
            foreach (var frame in page.Frames)
            {
                var block = new Canvas
                {
                    Width = frame.Width, Height = frame.Height,
                    Clip = new RectangleGeometry { Rect = new Rect(0, 0, frame.Width, frame.Height) },
                };
                Add(canvas, block, frame.X, frame.Y);
                if (frame.Chart is { } chart) Plot(block, chart);
                else
                {
                    var font = Math.Clamp(Math.Min(frame.Height * .65,
                        Math.Sqrt(frame.Width * frame.Height / Math.Max(1, frame.Text.Length))), 9, 32);
                    Add(block, new TextBlock
                    {
                        Text = frame.Text, Width = frame.Width, Height = frame.Height, FontSize = font,
                        Foreground = Brush(25, 36, 54), TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis,
                    }, 0, 0);
                }
            }
            _view.Child = new Border { Padding = new Thickness(PdfFitGeometry.PageFrameExtent / 2), Child = canvas };
            PageIndex = index;
            ReapplyFit();
        }
        catch { Fail(); }
    }

    private void Fail()
    {
        if (_closed || _failed) return;
        _failed = true;
        Failed?.Invoke();
    }

    private static void Plot(Canvas frame, OfficeChart chart)
    {
        var colors = new[] { Brush(13, 117, 136), Brush(225, 119, 55), Brush(96, 90, 185) };
        var ink = Brush(35, 48, 65);
        var grid = Brush(223, 229, 236);
        var width = frame.Width;
        var height = frame.Height;
        var font = Math.Clamp(Math.Min(width / 21, height / 16), 8, 15);
        var top = font;
        if (chart.Title.Length > 0)
        {
            Caption(chart.Title, 0, 0, width, font * 1.3, ink);
            top += font * 1.8;
        }
        if (chart.Pie)
        {
            var data = chart.Series[0];
            if (data.Name.Length > 0)
            {
                Caption(data.Name, 0, top, width, font, ink);
                top += font * 1.6;
            }
            PlotPie(frame, chart.Labels, data.Values, top, font, ink);
            return;
        }
        if (chart.Series.Any(s => s.Name.Length > 0))
        {
            var column = width / chart.Series.Count;
            for (var i = 0; i < chart.Series.Count; i++)
            {
                Add(frame, new Border { Background = colors[i], Width = font, Height = font }, column * i + 2, top + font * .2);
                Caption(chart.Series[i].Name, column * i + font + 3, top, column - font - 5, font, ink);
            }
            top += font * 2;
        }
        var labelHeight = chart.Labels.Count == 1 ? Math.Min(height * .22, font * 4) : font * 1.8;
        var bottom = height - labelHeight - font;
        if (bottom - top < 10) { top = height * .4; bottom = height * .7; }
        var left = font * 3.1;
        var plotWidth = width - left - font * .5;
        var pitch = plotWidth / chart.Labels.Count;
        var zero = Y(0);
        for (var step = 0; step <= 4; step++)
        {
            if (chart.Minimum == chart.Maximum || bottom - top < font * 7 && step % 2 != 0) continue;
            var value = chart.Maximum - (chart.Maximum - chart.Minimum) * step / 4;
            var y = Y(value);
            Add(frame, new Border { Width = plotWidth, Height = 1, Background = grid }, left, y);
            Caption($"{value:G3}", 0, y - font * .7, left - 1, font * .88, ink);
        }
        Add(frame, new Border { Width = plotWidth, Height = 1.5, Background = ink }, left, zero);
        for (var i = 0; i < chart.Labels.Count; i++)
            Caption(chart.Labels[i], left + pitch * i, bottom + font * .7, pitch, font, ink, labelHeight);
        for (var s = 0; s < chart.Series.Count; s++)
        {
            var series = chart.Series[s];
            var color = colors[s];
            var line = new Polyline { Stroke = color, StrokeThickness = 2, Points = new PointCollection() };
            if (chart.Line) frame.Children.Add(line);
            for (var i = 0; i < series.Values.Count; i++)
            {
                var value = series.Values[i];
                var y = Y(value);
                var center = left + pitch * (i + .5);
                var barWidth = pitch * .78 / chart.Series.Count;
                var x = center + (s - (chart.Series.Count - 1) * .5) * barWidth;
                FrameworkElement mark;
                if (chart.Line)
                {
                    line.Points.Add(new Point(center, y));
                    mark = new Ellipse { Width = 7, Height = 7, Fill = color };
                    Add(frame, mark, center - 3.5, y - 3.5);
                }
                else
                {
                    mark = new Border { Background = color, Width = barWidth * .94, Height = Math.Abs(y - zero) };
                    Add(frame, mark, x - barWidth * .47, Math.Min(y, zero));
                }
                ToolTipService.SetToolTip(mark, $"{series.Name}  {chart.Labels[i]}  {value:G}".Trim());
            }
        }

        double Y(double value) => top + chart.FromTop(value) * (bottom - top);
        void Caption(string text, double x, double y, double w, double size, Brush color, double? h = null)
        {
            var label = new TextBlock
            {
                Text = text, Width = Math.Max(1, w), Height = h ?? size * 1.6, TextAlignment = TextAlignment.Center,
                FontSize = size, Foreground = color, TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = h.HasValue ? TextWrapping.Wrap : TextWrapping.NoWrap,
            };
            ToolTipService.SetToolTip(label, text);
            Add(frame, label, x, y);
        }
    }

    private static void PlotPie(Canvas frame, IReadOnlyList<string> labels, IReadOnlyList<double> values,
        double top, double font, Brush ink)
    {
        SolidColorBrush[] colors = [Brush(13, 117, 136), Brush(225, 119, 55), Brush(96, 90, 185),
            Brush(57, 154, 102), Brush(183, 68, 103), Brush(196, 148, 23), Brush(55, 112, 197), Brush(115, 86, 70)];
        var height = frame.Height - top;
        var radius = Math.Min(frame.Width * .225, height * .46);
        var center = new Point(frame.Width * .245, top + height / 2);
        var pitch = Math.Min(font * 2, height / labels.Count);
        var labelSize = Math.Min(font, pitch * .68);
        var x = frame.Width * .51;
        var total = values.Sum();
        var start = -Math.PI / 2;
        for (var i = 0; i < labels.Count; i++)
        {
            var label = $"{labels[i]}  {values[i]:G}";
            if (values[i] > 0)
            {
                // 원 전체에 약 128개 점. 단일 양수 값은 완전한 원이며 0은 범례에만 남긴다.
                var sweep = Math.Tau * (values[i] / total);
                var steps = Math.Max(1, (int)Math.Ceiling(sweep * 128 / Math.Tau));
                var sector = new Polygon { Fill = colors[i], Points = new PointCollection { center } };
                for (var j = 0; j <= steps; j++)
                {
                    var angle = start + sweep * j / steps;
                    sector.Points.Add(new Point(center.X + radius * Math.Cos(angle), center.Y + radius * Math.Sin(angle)));
                }
                ToolTipService.SetToolTip(sector, label);
                Add(frame, sector, 0, 0);
                start += sweep;
            }
            var y = center.Y + (i - labels.Count / 2.0) * pitch;
            Add(frame, new Border { Width = labelSize, Height = labelSize, Background = colors[i] },
                x, y + (pitch - labelSize) / 2);
            var caption = new TextBlock
            {
                Text = label, FontSize = labelSize, Foreground = ink,
                Width = frame.Width - x - labelSize - 6, Height = pitch,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            ToolTipService.SetToolTip(caption, label);
            Add(frame, caption, x + labelSize + 4, y);
        }
    }

    private static SolidColorBrush Brush(byte r, byte g, byte b) => new(Color.FromArgb(255, r, g, b));

    private static void Add(Canvas canvas, FrameworkElement element, double x, double y)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        canvas.Children.Add(element);
    }
}
