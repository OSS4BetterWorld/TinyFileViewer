using System.IO;
using System.Windows.Media.Imaging;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Services;

namespace TinyFileViewer.Tests;

public class ImageCodecAndCacheTests : IDisposable
{
    private readonly string _tempDir;

    public ImageCodecAndCacheTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TinyFileViewerImageCodecTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void Codec_RoundTripsPngWithAlphaAndCacheInvalidateReloadsUpdatedFile()
    {
        var codec = new WpfImageCodecService();
        var cache = new ImageCacheService(capacity: 4);
        string pngPath = Path.Combine(_tempDir, "sample.png");

        var original = RawImageBuffer.CreateSolid(4, 4, new ImageColor(10, 200, 30, 128));
        codec.SaveToFile(original, pngPath);

        var loadedBmp = cache.LoadImage(pngPath);
        var decoded = codec.FromBitmapSource(loadedBmp);
        Assert.Equal(4, decoded.Width);
        Assert.Equal(4, decoded.Height);
        Assert.True(decoded.HasTransparency());
        Assert.Equal(128, decoded.GetPixel(0, 0).A);

        // Overwrite with solid blue and invalidate cache
        var updated = RawImageBuffer.CreateSolid(4, 4, new ImageColor(0, 0, 255, 255));
        codec.SaveToFile(updated, pngPath);
        cache.Invalidate(pngPath);

        var reloadedBmp = cache.LoadImage(pngPath);
        var reloaded = codec.FromBitmapSource(reloadedBmp);
        Assert.False(reloaded.HasTransparency());
        Assert.Equal(new ImageColor(0, 0, 255, 255), reloaded.GetPixel(0, 0));
    }

    [Fact]
    public void Codec_DetectsAlphaSupportByExtension()
    {
        var codec = new WpfImageCodecService();
        Assert.True(codec.FormatSupportsAlpha("icon.png"));
        Assert.True(codec.FormatSupportsAlpha("anim.gif"));
        Assert.True(codec.FormatSupportsAlpha("scan.tiff"));
        Assert.False(codec.FormatSupportsAlpha("photo.jpg"));
        Assert.False(codec.FormatSupportsAlpha("photo.jpeg"));
        Assert.False(codec.FormatSupportsAlpha("bitmap.bmp"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
