using System.Runtime.InteropServices.WindowsRuntime;
using KOTU.Core.Routing;
using KOTU.Core.Threading;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace KOTU.Module.Archive;

public sealed partial class ArchiveView
{
    private readonly LatestRequest _previewRequest = new();
    private ExplorerFileIdentity? _previewIdentity;
    private ArchiveRow? _previewRow;
    private byte[]? _pdfBytes;
    private uint _pageIndex;

    private ArchiveRow? SelectedPreviewRow =>
        !_busy && !_showBatchResults && _archivePath is not null && EntryList.SelectedItems.Count == 1 &&
        EntryList.SelectedItems[0] is ArchiveRow row && !row.Node.IsDirectory && ArchivePreview.Kind(row.Name) != null
            ? row : null;

    private void UpdatePreviewButton() => PreviewButton.IsEnabled = SelectedPreviewRow is not null;

    private void OnPreviewSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_previewRow is not null && _previewRow != SelectedPreviewRow) ClosePreview();
        UpdatePreviewButton();
    }

    private void OnClosePreviewClick(object sender, RoutedEventArgs e) => ClosePreview();

    private void ClosePreview()
    {
        if (_previewRow is null) return;
        _previewRow = null;
        _previewRequest.Cancel();
        _pdfBytes = null;
        PreviewImage.Source = null;
        AutomationProperties.SetName(PreviewImage, string.Empty);
        PreviewText.Text = PreviewTitle.Text = PreviewMessage.Text = string.Empty;
        PreviewScroll.Visibility = PreviewPane.Visibility = PreviewPages.Visibility = Visibility.Collapsed;
        ClosePreviewButton.Visibility = Visibility.Collapsed;
        PreviewButton.Visibility = EntryHeaders.Visibility = EntryList.Visibility = Visibility.Visible;
        UpdatePreviewButton();
        if (_attached) PreviewButton.Focus(FocusState.Programmatic);
    }

    private async void OnPreviewClick(object sender, RoutedEventArgs e)
    {
        if (!_attached || _previewRow is not null || SelectedPreviewRow is not { } row ||
            _archivePath is not { } archive || _viewDialog is not null) return;
        _previewRow = row;
        var request = _previewRequest.Begin();
        PreviewButton.Visibility = EntryHeaders.Visibility = EntryList.Visibility = Visibility.Collapsed;
        ClosePreviewButton.Visibility = PreviewPane.Visibility = Visibility.Visible;
        ClosePreviewButton.Focus(FocusState.Programmatic);
        PreviewTitle.Text = row.Name;
        PreviewMessage.Text = "Loading preview…";
        var backend = _backend;
        var identity = _previewIdentity;
        var password = _password;
        var path = row.Node.FullPath;
        var size = row.Node.Size;
        var kind = ArchivePreview.Kind(path);
        try
        {
            byte[] bytes;
            while (true)
            {
                try
                {
                    bytes = await Worker.Run(ctx => ArchivePreviewSource.Read(identity,
                        () => ExplorerFileIdentity.ReadLocal(archive, false, ctx.Cancellation),
                        () => backend.ReadPreview(archive, path, size, password, ctx.Cancellation)), request);
                    break;
                }
                catch (ArchivePasswordException)
                {
                    request.ThrowIfCancellationRequested();
                    password = await PromptPasswordAsync();
                    request.ThrowIfCancellationRequested();
                    if (password is null) { ClosePreview(); return; }
                }
            }
            request.ThrowIfCancellationRequested();
            _password = password;
            if (kind == PreviewKind.Text)
            {
                var text = await Worker.Run(_ => ArchivePreview.DecodeText(bytes), request);
                request.ThrowIfCancellationRequested();
                PreviewMessage.Text = text.Length == 0 ? "Empty text file" : string.Empty;
                PreviewText.Text = text;
                PreviewScroll.Visibility = Visibility.Visible;
                PreviewScroll.ChangeView(null, 0, null, true);
            }
            else
            {
                if (kind == PreviewKind.Pdf) _pdfBytes = bytes;
                await ShowPageAsync(bytes, 0, request);
            }
        }
        catch (Exception ex) { PreviewError(ex, request); }
    }

    private async void OnPreviewPageClick(object sender, RoutedEventArgs e)
    {
        if (_pdfBytes is not { } bytes || !_attached) return;
        var request = _previewRequest.Begin();
        try { await ShowPageAsync(bytes, ReferenceEquals(sender, NextPage) ? _pageIndex + 1 : _pageIndex - 1, request); }
        catch (Exception ex) { PreviewError(ex, request); }
    }

    private async Task ShowPageAsync(byte[] bytes, uint index, CancellationToken request)
    {
        bool pdf = _pdfBytes != null;
        PreviewMessage.Text = "Loading preview…";
        PreviewImage.Source = null;
        var frame = await Worker.Run(ctx => ArchivePreviewRaster.Render(bytes, pdf, index, ctx.Cancellation), request);
        request.ThrowIfCancellationRequested();
        var image = new WriteableBitmap(frame.Width, frame.Height);
        using (var output = image.PixelBuffer.AsStream()) output.Write(frame.Bgra);
        image.Invalidate();
        PreviewImage.Source = image;
        PreviewMessage.Text = string.Empty;
        AutomationProperties.SetName(PreviewImage, PreviewTitle.Text);
        if (!pdf) return;
        _pageIndex = index;
        PageNumber.Text = $"{index + 1} / {frame.PageCount}";
        PreviousPage.IsEnabled = index > 0;
        NextPage.IsEnabled = index + 1 < frame.PageCount;
        PreviewPages.Visibility = Visibility.Visible;
    }

    private void PreviewError(Exception ex, CancellationToken request)
    {
        if (request.IsCancellationRequested || !_attached) return;
        PreviewMessage.Text = ex is InvalidDataException ? ex.Message :
            "Preview unavailable. The file may be damaged, protected or unsupported.";
    }
}

internal static class ArchivePreviewSource
{
    internal static byte[] Read(ExplorerFileIdentity? listed, Func<ExplorerFileIdentity?> inspect, Func<byte[]> read)
    {
        const string message = "The archive changed or could not be verified. Reopen it from a local folder to preview files.";
        if (listed is null || inspect() != listed) throw new InvalidDataException(message);
        var bytes = read();
        if (inspect() != listed) throw new InvalidDataException(message);
        return bytes;
    }
}
