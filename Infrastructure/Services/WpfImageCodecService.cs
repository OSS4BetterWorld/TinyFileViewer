using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Telemetry;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.Services;

/// <summary>
/// WPF / WIC implementation of <see cref="IImageCodecService"/>.
/// Converts between <see cref="BitmapSource"/> and <see cref="RawImageBuffer"/> (BGRA32) and persists via WIC encoders.
/// </summary>
public sealed class WpfImageCodecService : IImageCodecService
{
    public RawImageBuffer FromBitmapSource(object bitmapSource)
    {
        if (bitmapSource is not BitmapSource source)
        {
            throw new ArgumentException("Expected a WPF BitmapSource instance.", nameof(bitmapSource));
        }

        BitmapSource bgra = source.Format == PixelFormats.Bgra32
            ? source
            : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);

        int width = bgra.PixelWidth;
        int height = bgra.PixelHeight;
        int stride = width * 4;
        byte[] pixels = new byte[stride * height];
        bgra.CopyPixels(pixels, stride, 0);

        return new RawImageBuffer(width, height, pixels, bgra.DpiX, bgra.DpiY);
    }

    public object ToBitmapSource(RawImageBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        var bmp = BitmapSource.Create(
            buffer.Width,
            buffer.Height,
            buffer.DpiX,
            buffer.DpiY,
            PixelFormats.Bgra32,
            palette: null,
            buffer.Pixels,
            buffer.Stride);
        bmp.Freeze();
        return bmp;
    }

    public void SaveToFile(RawImageBuffer buffer, string filePath, int jpegQuality = 92)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        string fullPath = Path.GetFullPath(filePath);
        using var span = ViewerTelemetry.StartSpan("ImageCodec.Save", Path.GetFileName(fullPath));

        BitmapSource bmp = (BitmapSource)ToBitmapSource(buffer);
        string ext = Path.GetExtension(fullPath).ToLowerInvariant();
        BitmapEncoder encoder = ext switch
        {
            ".jpg" or ".jpeg" => new JpegBitmapEncoder { QualityLevel = Math.Clamp(jpegQuality, 1, 100) },
            ".bmp" => new BmpBitmapEncoder(),
            ".gif" => new GifBitmapEncoder(),
            ".tif" or ".tiff" => new TiffBitmapEncoder(),
            _ => new PngBitmapEncoder()
        };

        encoder.Frames.Add(BitmapFrame.Create(bmp));

        string directory = Path.GetDirectoryName(fullPath) ?? Environment.CurrentDirectory;
        Directory.CreateDirectory(directory);
        string tempPath = Path.Combine(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                encoder.Save(fs);
            }
            File.Move(tempPath, fullPath, overwrite: true);
        }
        catch
        {
            if (File.Exists(tempPath))
            {
                try { File.Delete(tempPath); } catch { /* ignore cleanup error */ }
            }
            throw;
        }
    }

    public bool FormatSupportsAlpha(string filePath)
    {
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        return ext is ".png" or ".gif" or ".tif" or ".tiff" or ".webp";
    }
}
