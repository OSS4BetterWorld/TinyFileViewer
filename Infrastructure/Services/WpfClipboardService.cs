using System.Windows;
using System.Windows.Media.Imaging;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Telemetry;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.Services;

public sealed class WpfClipboardService : IClipboardService
{
    public void SetText(string text)
    {
        using var span = ViewerTelemetry.StartSpan("Clipboard.SetText", $"len={text?.Length ?? 0}");
        Clipboard.SetText(text ?? string.Empty);
    }

    public void SetImage(object bitmapSource)
    {
        if (bitmapSource is not BitmapSource bmp)
        {
            throw new ArgumentException("Expected a BitmapSource instance.", nameof(bitmapSource));
        }

        using var span = ViewerTelemetry.StartSpan("Clipboard.SetImage", $"{bmp.PixelWidth}x{bmp.PixelHeight}");
        Clipboard.SetImage(bmp);
    }

    public void SetImageRegion(BitmapSource source, ImageRegion region)
    {
        var clamped = region.ClampToBounds(source.PixelWidth, source.PixelHeight);
        if (clamped.IsEmpty)
        {
            return;
        }

        using var span = ViewerTelemetry.StartSpan("Clipboard.SetImageRegion", $"{clamped.Width}x{clamped.Height}");
        var rect = new Int32Rect(clamped.X, clamped.Y, clamped.Width, clamped.Height);
        var cropped = new CroppedBitmap(source, rect);
        cropped.Freeze();
        Clipboard.SetImage(cropped);
    }
}
