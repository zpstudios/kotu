using KOTU.Core.Contracts;
using KOTU.Core.Threading;
using KOTU.DocumentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace KOTU.Module.Document;

/// <summary>A45: HWP 쪽 보기와 오피스 본문 읽기 화면.</summary>
public sealed partial class OfficeTextView : UserControl, IContentStateSource, IContentOpenFailedSource,
    IBottomBarProvider, IBottomOverlayConsumer, IDriveStripHost, ITrayStatusProvider, IContentInfoProvider, IEditorEscapeSource, ITextSearchTarget
{
    private readonly string _path;
    private readonly CancellationTokenSource _cancel = new();
    private ModuleWorker? _worker;
    private OfficeTextPreview? _preview;
    private HwpPagePane? _pages;
    private OfficeGraphicPane? _graphics;
    private object? _bottomOverlay;
    private string _textNotice;
    private bool _showPages;
    private bool _started;
    private bool _closed;

    public event Action<string>? ContentOpened;
    public event Action? ContentOpenFailed;
    public event Action? EditorEscapeRequested;
    public event Action? TrayStatusChanged;

    public OfficeTextView(string path)
    {
        InitializeComponent();
        InitializeOfficeSearch();
        KOTU.Core.Appearance.DesignScope.ProtectContent(TextList);
        KOTU.Core.Appearance.DesignScope.ProtectContent(PageHost);
        _path = path;
        FileNameText.Text = Path.GetFileName(path);
        _textNotice = Path.GetExtension(path).Equals(".hwp", StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : "Text preview. Tables are flattened. Page breaks, chart data and reading order may differ. Formulas show saved values or notation. Export to PDF for the original layout and graphics.";
        Loaded += OnLoaded;
        Unloaded += (_, _) =>
        {
            if (_closed) return;
            _closed = true;
            SetHwpFocusBar(null);
            OfficeFindBar.SetSource(null);
            OfficeFindBar.Suspend();
            _cancel.Cancel();
            // 파싱·정보 조회가 토큰을 다 쓴 뒤 워커 큐에서 폐기한다.
            if (_worker is { } worker) worker.Post(_cancel.Dispose);
            else _cancel.Dispose();
            _worker?.Dispose();
            _worker = null;
            PageControls.Detach();
            _pages?.Close();
            _pages = null;
            _graphics?.Close();
            _graphics = null;
            _preview = null;
            TextList.ItemsSource = null;
        };
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_started || _closed) return;
        _started = true;
        _worker = new ModuleWorker("KOTU office preview worker");
        try
        {
            var result = await _worker.Run(_ =>
            {
                var (preview, source) = OfficeTextReader.ReadForDisplay(_path, _cancel.Token);
                return (Preview: preview, Source: source, Chunks: Chunk(preview));
            }, _cancel.Token);
            if (_closed) return;
            _preview = result.Preview;
            _textChunks = result.Chunks;
            TextList.ItemsSource = result.Chunks;
            if (_preview.Truncated)
                _textNotice = (_textNotice + " Preview limited to the first 200,000 characters; Copy text also copies only this preview.").TrimStart();
            CopyButton.IsEnabled = _preview.Text.Length > 0;
            if (result.Source is not null)
            {
                InitializeHwpFocus();
                _pages = new HwpPagePane(PageHost, () => EditorEscapeRequested?.Invoke());
                if (_bottomOverlay is { } overlay) _pages.SetBottomOverlay(overlay);
                _pages.Failed += PageFailed;
                _pages.SearchCommand += command => OfficeFindBar.TryCommand(command, fromBody: true);
                _pages.SearchBodyInteraction += OfficeFindBar.ObserveBodyInteraction;
                PageControls.Attach(_pages);
            }
            else if (_preview.Graphics.Count > 0)
            {
                try
                {
                    _graphics = new OfficeGraphicPane(PageHost, _preview.Graphics);
                    _graphics.Failed += PageFailed;
                    if (_bottomOverlay is { } overlay) _graphics.SetBottomOverlay(overlay);
                    PageControls.Attach(_graphics);
                }
                catch { DropGraphics(); }
            }
            SetView(_pages is not null || (_graphics is not null && _preview.Format == "ODP"));
            ContentOpened?.Invoke(_path);
            if (!_closed && result.Source is not null && _pages is { } pane)
            {
                await pane.OpenAsync(result.Source, _cancel.Token);
                if (_closed) return;
                UpdateOfficeSearchSource();
                if (_showPages && pane.PageCount > 0) FocusHwpReader(initial: true);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (_closed) return;
            StatusText.Text = "Unable to preview this document. " + ex.Message;
            FileNameText.Text = "No file open";
            ContentOpenFailed?.Invoke();
        }
    }

    private void PageFailed()
    {
        // WebView2 이벤트 핸들러가 반환된 다음 컨트롤을 닫는다.
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_closed || (_pages is null && _graphics is null)) return;
            PageControls.Detach();
            _pages?.Close();
            _pages = null;
            DropGraphics();
            _textNotice = ("Page preview unavailable for this document. Showing text preview. " + _textNotice).TrimEnd();
            SetView(false);
        });
    }

    private void DropGraphics()
    {
        if (_graphics is null) return;
        PageControls.Detach();
        _graphics.Close();
        _graphics = null;
    }

    private void SwitchView(object sender, RoutedEventArgs e) =>
        SetView(!_showPages && (_pages is not null || _graphics is not null));

    private void SetView(bool pages)
    {
        if (pages && _graphics is { } graphics)
        {
            try { graphics.Open(); }
            catch { DropGraphics(); pages = false; }
        }
        if (!pages) _graphics?.Suspend();
        _showPages = pages;
        var slides = _preview?.Format == "ODP";
        ViewMode.Visibility = _pages is null && _graphics is null ? Visibility.Collapsed : Visibility.Visible;
        var viewAction = pages ? "Text view" : _graphics is null ? "Page view" : slides ? "Slide view" : "Chart view";
        AutomationProperties.SetName(ViewMode, viewAction);
        ToolTipService.SetToolTip(ViewMode, viewAction);
        ViewModeIcon.Glyph = pages ? "\uE8A5" : "\uE890";
        PageControls.Visibility = PageHost.Visibility = pages ? Visibility.Visible : Visibility.Collapsed;
        Notice.Text = !pages ? _textNotice : _graphics is null ? "" : slides
            ? "Slide preview. Styling and charts are approximate. Some objects may be omitted. Search opens text view."
            : "Chart preview from saved values. Some charts may be omitted. Search opens text view.";
        Notice.Visibility = Notice.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        var textVisibility = pages ? Visibility.Collapsed : Visibility.Visible;
        TextList.Visibility = CopyButton.Visibility = TextSmaller.Visibility = TextLarger.Visibility = textVisibility;
        StatusText.Text = "No previewable text was found. Export to PDF to view graphical content.";
        StatusText.Visibility = !pages && _preview?.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        TrayStatusChanged?.Invoke();
        UpdateOfficeSearchSource();
    }

    // 한 개의 거대한 TextBox 대입 대신 짧은 문자열 목록을 가상화한다.
    private static IReadOnlyList<OfficeTextChunk> Chunk(OfficeTextPreview preview)
    {
        var result = new List<OfficeTextChunk>();
        var text = preview.Text;
        var boundary = 0;
        for (var start = 0; start < text.Length;)
        {
            // 새 페이지와 슬라이드는 독립된 행에서 시작하되 검색·복사 위치는 본문과 동일하다.
            while (boundary < preview.PageStarts.Count && preview.PageStarts[boundary] <= start) boundary++;
            var end = boundary < preview.PageStarts.Count ? preview.PageStarts[boundary] : text.Length;
            var length = Math.Min(2048, end - start);
            if (start + length < end)
            {
                var line = text.LastIndexOf('\n', start + length - 1, length);
                if (line >= start) length = line - start + 1;
                else if (char.IsHighSurrogate(text[start + length - 1])) length--;
            }
            result.Add(new(text.Substring(start, length), start));
            start += length;
        }
        return result;
    }

    private void CopyText(object sender, RoutedEventArgs e)
    {
        if (_preview is null) return;
        try
        {
            var data = new DataPackage();
            data.SetText(_preview.Text);
            Clipboard.SetContent(data);
        }
        catch { StatusText.Text = "The clipboard is currently unavailable."; StatusText.Visibility = Visibility.Visible; }
    }

    private void SmallerText(object sender, RoutedEventArgs e) => TextList.FontSize = Math.Max(10, TextList.FontSize - 2);
    private void LargerText(object sender, RoutedEventArgs e) => TextList.FontSize = Math.Min(40, TextList.FontSize + 2);
    public object? TakeBottomBar() { RootGrid.Children.Remove(BottomBar); PageHost.Margin = new Thickness(0); return BottomBar; }

    public object ExplorerFilterSlot => FilenameFilterSlot;
    public void SetBottomOverlay(object overlay)
    {
        _bottomOverlay = overlay;
        if (_hwpFocusBar is not null) SetHwpFocusBar(overlay as UIElement ?? BottomBar);
        _pages?.SetBottomOverlay(overlay);
        _graphics?.SetBottomOverlay(overlay);
    }
    public void AttachDriveStrip(object strip) => DriveStripHost.Content = strip as UIElement;
    public void ShowDriveStrip(bool show)
    {
        DriveStripHost.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        FileNameText.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
    }
    public TrayStatus GetTrayStatus() => _preview is null ? TrayStatus.Idle("DOC") : TrayStatus.Open(_preview.Format, _showPages ? "PAGE" : "TXT");
    public async Task<IReadOnlyList<ContentInfoItem>?> GetContentInfoAsync()
    {
        if (_closed || _preview is null || _worker is null) return null;
        try
        {
            var rows = await _worker.Run(_ => DocumentQuickInfo.BuildRows(_path), _cancel.Token);
            return _closed ? null : rows;
        }
        catch { return null; }
    }
}
