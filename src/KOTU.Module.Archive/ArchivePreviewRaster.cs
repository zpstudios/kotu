using Windows.Data.Pdf;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace KOTU.Module.Archive;

// Runs on the archive worker. Only the requested PDF page or the first image frame is rasterized.
internal sealed record ArchivePreviewRaster(int Width, int Height, byte[] Bgra, uint PageCount)
{
    internal static (uint Width, uint Height) Fit(double width, double height, bool pdf)
    {
        if (!double.IsFinite(width) || !double.IsFinite(height) || width <= 0 || height <= 0 ||
            width > 32768 || height > 32768 || (!pdf && width * height > 40_000_000))
            throw new InvalidDataException("The dimensions exceed the preview limit.");
        var scale = Math.Min(pdf ? 2 : 1, 2048 / Math.Max(width, height));
        return ((uint)Math.Max(1, Math.Round(width * scale)), (uint)Math.Max(1, Math.Round(height * scale)));
    }

    internal static ArchivePreviewRaster Render(byte[] bytes, bool pdf, uint pageIndex, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var stream = new MemoryStream(bytes, writable: false).AsRandomAccessStream();
        if (!pdf) return Decode(stream, 0, token);

        var document = PdfDocument.LoadFromStreamAsync(stream).AsTask(token).GetAwaiter().GetResult();
        if (pageIndex >= document.PageCount) throw new InvalidDataException("This page is unavailable.");
        using var page = document.GetPage(pageIndex);
        var target = Fit(page.Size.Width, page.Size.Height, true);
        using var output = new InMemoryRandomAccessStream();
        page.RenderToStreamAsync(output, new PdfPageRenderOptions
        {
            DestinationWidth = target.Width,
            DestinationHeight = target.Height,
        }).AsTask(token).GetAwaiter().GetResult();
        output.Seek(0);
        return Decode(output, document.PageCount, token);
    }

    private static ArchivePreviewRaster Decode(IRandomAccessStream stream, uint pageCount, CancellationToken token)
    {
        var decoder = BitmapDecoder.CreateAsync(stream).AsTask(token).GetAwaiter().GetResult();
        var size = Fit(decoder.PixelWidth, decoder.PixelHeight, false);
        var transform = new BitmapTransform
        {
            ScaledWidth = size.Width,
            ScaledHeight = size.Height,
            InterpolationMode = BitmapInterpolationMode.Fant,
        };
        var data = decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform,
            ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb)
            .AsTask(token).GetAwaiter().GetResult();
        token.ThrowIfCancellationRequested();
        var pixels = data.DetachPixelData();
        if (pixels.Length != size.Width * size.Height * 4) throw new InvalidDataException("Unexpected image size.");
        var swap = decoder.PixelWidth != decoder.OrientedPixelWidth;
        return swap
            ? new((int)size.Height, (int)size.Width, pixels, pageCount)
            : new((int)size.Width, (int)size.Height, pixels, pageCount);
    }
}
