using System.Runtime.InteropServices.WindowsRuntime;
using KOTU.Core.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Diff = KOTU.Core.Routing.ExplorerComparison;

namespace KOTU.App.Controls;

public sealed partial class ThumbnailExplorer
{
    private async Task ShowComparisonAsync(MenuIntent intent)
    {
        if (ColumnSession is not { } session || XamlRoot is not { } root ||
            App.Services.GetRequiredService<WindowManager>().FindWindowForRoot(root) is not { } owner) return;
        var files = intent.Target.Working;
        var gate = ExplorerDialogs.GateFor(root);
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(intent.Vm.Requests.Token);
        var token = lifetime.Token;
        var acquired = false;
        var visible = false;
        ContentDialog? dialog = null;
        bool Current() => !token.IsCancellationRequested && ReferenceEquals(XamlRoot, root) &&
            ReferenceEquals(ColumnSession, session) && MenuStillCurrent(intent, MenuCommand.Compare);
        void Hide()
        {
            if (!visible) return;
            try { dialog?.Hide(); }
            catch { /* Owner already closed. */ }
        }
        void OnUnloaded(object sender, RoutedEventArgs args) => lifetime.Cancel();
        void OnClosed(object sender, WindowEventArgs args) { lifetime.Cancel(); Hide(); }
        void OnViewChanged(string folder, IReadOnlyList<ExplorerListing.Entry> entries) => lifetime.Cancel();
        void OnNavigation(string folder) => lifetime.Cancel();
        using var registration = token.Register(() => DispatcherQueue.TryEnqueue(Hide));
        Unloaded += OnUnloaded;
        owner.Closed += OnClosed;
        session.ViewChanged += OnViewChanged;
        session.NavigationStarted += OnNavigation;
        try
        {
            await gate.WaitAsync(token);
            acquired = true;
            if (!Current()) return;
            var body = new StackPanel { Spacing = 10, MaxWidth = 920 };
            // Let the layout constrain the desired width in narrow windows.
            body.Children.Add(new Border { Width = 920, Height = 0 });
            body.Children.Add(ComparisonPair(NameLabel(files[0]), NameLabel(files[1])));
            var status = new TextBlock { Text = "Comparing…", TextWrapping = TextWrapping.Wrap };
            body.Children.Add(status);
            dialog = new ContentDialog { XamlRoot = root, Title = "Compare files", CloseButtonText = "Close",
                Content = new ScrollViewer { Content = body, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    MaxHeight = Math.Clamp(root.Size.Height - 200, 120, 560) } };
            dialog.Resources["ContentDialogMaxWidth"] = 980d;
            dialog.Closing += (_, _) => { visible = false; lifetime.Cancel(); };
            visible = true;
            var showing = dialog.ShowAsync();
            _ = LoadAsync();
            await showing;

            async Task LoadAsync()
            {
                try
                {
                    var result = await Diff.CompareAsync(files, DecodeComparisonImageAsync, token);
                    if (!visible || !Current()) { Hide(); return; }
                    var height = Math.Clamp(root.Size.Height - 350, 130, 420);
                    if (result is Diff.Text text) ShowTextComparison(body, status, text, height);
                    if (result is Diff.Images<ThumbnailRaster.Pixels> images)
                        ShowImageComparison(body, status, images, height);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { }
                catch (Exception ex)
                {
                    if (!visible || token.IsCancellationRequested) return;
                    status.Text = ex switch
                    {
                        InvalidDataException => ex.Message,
                        System.Text.DecoderFallbackException => "Unsupported text encoding. Try UTF-8, Unicode with a BOM or CP949.",
                        IOException or UnauthorizedAccessException => "Check both files are unchanged and local, with no links or online-only items in their paths.",
                        _ => "Could not read both files. Check their format and try again."
                    };
                }
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            visible = false;
            lifetime.Cancel();
            session.ViewChanged -= OnViewChanged;
            session.NavigationStarted -= OnNavigation;
            owner.Closed -= OnClosed;
            Unloaded -= OnUnloaded;
            if (acquired) gate.Release();
        }

        static TextBlock NameLabel(ExplorerListing.Entry file)
        {
            var name = new TextBlock { Text = file.Name, FontSize = 16, TextTrimming = TextTrimming.CharacterEllipsis };
            ToolTipService.SetToolTip(name, file.Path);
            return name;
        }
    }

    private static Grid ComparisonPair(FrameworkElement left, FrameworkElement right)
    {
        var pair = new Grid { ColumnSpacing = 12 };
        pair.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        pair.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(right, 1);
        pair.Children.Add(left);
        pair.Children.Add(right);
        return pair;
    }

    private static void ShowTextComparison(StackPanel body, TextBlock status, Diff.Text result, double height)
    {
        var edits = result.Rows.Where(r => r.Kind != Diff.Change.Same).ToArray();
        int added = edits.Count(r => r.Kind == Diff.Change.Added);
        int removed = edits.Count(r => r.Kind == Diff.Change.Removed);
        status.Text = $"{result.LeftEncoding} / {result.RightEncoding}   ·   + {added} added   − {removed} removed   ~ {edits.Length - added - removed} changed";
        const int pageSize = 20;
        var page = 0;
        var prev = new Button { Content = "Previous" };
        var next = new Button { Content = "Next" };
        var changes = new CheckBox { Content = "Changes only", IsChecked = edits.Length > 0, IsEnabled = edits.Length > 0 };
        var range = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        tools.Children.Add(prev);
        tools.Children.Add(next);
        tools.Children.Add(range);
        body.Children.Add(tools);
        body.Children.Add(changes);
        var rows = new StackPanel { Spacing = 6 };
        var view = new ScrollViewer { Content = rows, Height = height, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        body.Children.Add(view);
        prev.Click += (_, _) => { page--; Draw(); };
        next.Click += (_, _) => { page++; Draw(); };
        changes.Click += (_, _) => { page = 0; Draw(); };
        Draw();

        void Draw()
        {
            var items = changes.IsChecked == true ? edits : result.Rows;
            var start = page * pageSize;
            var end = Math.Min(start + pageSize, items.Count);
            rows.Children.Clear();
            prev.IsEnabled = start > 0;
            next.IsEnabled = end < items.Count;
            range.Text = items.Count == 0 ? "Both files are empty" : $"{start + 1}–{end} of {items.Count}";
            for (int i = start; i < end; i++)
            {
                var row = items[i];
                var mark = row.Kind switch { Diff.Change.Added => "+", Diff.Change.Removed => "−", Diff.Change.Changed => "~", _ => " " };
                var pair = ComparisonPair(Cell(row.LeftLine, row.Left, mark), Cell(row.RightLine, row.Right, mark));
                if (row.Kind != Diff.Change.Same)
                    pair.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(35, 54, 143, 212));
                rows.Children.Add(pair);
            }
            view.ChangeView(null, 0, null, true);
        }

        static TextBlock Cell(int? number, string? value, string mark) => new()
        {
            Text = number is null ? "" : $"{mark} {number} │ {value}",
            FontFamily = new FontFamily("Consolas"), IsTextSelectionEnabled = true, TextWrapping = TextWrapping.Wrap,
        };
    }

    private static async Task<ThumbnailRaster.Pixels> DecodeComparisonImageAsync(byte[] bytes, CancellationToken token)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        var decoder = await BitmapDecoder.CreateAsync(stream.AsRandomAccessStream()).AsTask(token);
        if ((ulong)decoder.PixelWidth * decoder.PixelHeight > 64_000_000)
            throw new InvalidDataException("Comparison supports images up to 64 megapixels.");
        var size = ThumbnailRaster.Fit(decoder.PixelWidth, decoder.PixelHeight, new(2048, 2048));
        var transform = new BitmapTransform { ScaledWidth = (uint)size.Width, ScaledHeight = (uint)size.Height,
            InterpolationMode = BitmapInterpolationMode.Fant };
        var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
            transform, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb).AsTask(token);
        token.ThrowIfCancellationRequested();
        var data = pixels.DetachPixelData();
        if (data.Length != size.Width * size.Height * 4) throw new InvalidDataException("Unexpected image dimensions.");
        return decoder.OrientedPixelWidth == decoder.PixelWidth
            ? new(size.Width, size.Height, data) : new(size.Height, size.Width, data);
    }

    private static void ShowImageComparison(StackPanel body, TextBlock status, Diff.Images<ThumbnailRaster.Pixels> images, double height)
    {
        var zoom = new Slider { Minimum = 1, Maximum = 8, StepFrequency = 0.25, Value = 1 };
        var fit = new Button { Content = "Fit" };
        var bar = new Grid { ColumnSpacing = 12 };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(fit, 1);
        bar.Children.Add(zoom);
        bar.Children.Add(fit);
        body.Children.Add(bar);
        var left = new CompositeTransform();
        var right = new CompositeTransform();
        double x = 0, y = 0, paneWidth = 0;
        var first = Pane(images.Left, left);
        var second = Pane(images.Right, right);
        body.Children.Add(ComparisonPair(first, second));
        zoom.ValueChanged += (_, _) => Update();
        fit.Click += (_, _) => zoom.Value = 1;
        Update();

        void Update()
        {
            var scale = zoom.Value;
            var maxX = paneWidth * (scale - 1) / 2;
            var maxY = height * (scale - 1) / 2;
            x = Math.Clamp(x, -maxX, maxX);
            y = Math.Clamp(y, -maxY, maxY);
            left.ScaleX = left.ScaleY = right.ScaleX = right.ScaleY = scale;
            left.TranslateX = right.TranslateX = x;
            left.TranslateY = right.TranslateY = y;
            status.Text = $"Shared zoom {scale:P0} of fit · Drag either preview to pan · First frame, up to 2048 px";
        }

        Grid Pane(ThumbnailRaster.Pixels pixels, CompositeTransform transform)
        {
            var bitmap = new WriteableBitmap(pixels.Width, pixels.Height);
            using (var output = bitmap.PixelBuffer.AsStream()) output.Write(pixels.Bgra);
            bitmap.Invalidate();
            var pane = new Grid { Height = height, Background = new SolidColorBrush(Windows.UI.Color.FromArgb(22, 128, 128, 128)) };
            pane.Children.Add(new Image { Source = bitmap, Stretch = Stretch.Uniform,
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = transform });
            pane.SizeChanged += (_, e) =>
            {
                paneWidth = e.NewSize.Width;
                pane.Clip = new RectangleGeometry { Rect = new Rect(0, 0, paneWidth, e.NewSize.Height) };
            };
            Point? last = null;
            pane.PointerPressed += (_, e) =>
            {
                var point = e.GetCurrentPoint(pane);
                if (zoom.Value <= 1 || !point.Properties.IsLeftButtonPressed || !pane.CapturePointer(e.Pointer)) return;
                last = point.Position;
                e.Handled = true;
            };
            pane.PointerMoved += (_, e) =>
            {
                if (last is not { } start) return;
                var end = e.GetCurrentPoint(pane).Position;
                x += end.X - start.X;
                y += end.Y - start.Y;
                last = end;
                Update();
                e.Handled = true;
            };
            pane.PointerReleased += (_, e) => { last = null; pane.ReleasePointerCapture(e.Pointer); };
            pane.PointerCaptureLost += (_, _) => last = null;
            return pane;
        }
    }
}
