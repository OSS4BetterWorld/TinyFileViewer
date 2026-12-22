using System.IO;
using System.Windows.Media.Imaging;
using TinyFileViewer.Application.Telemetry;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Caching;

namespace TinyFileViewer.Infrastructure.Services;

/// <summary>
/// LRU-cached image decoder that loads images with BitmapCacheOption.OnLoad
/// so source files remain unlocked on disk.
/// </summary>
public sealed class ImageCacheService
{
    private readonly LruCache<string, BitmapSource> _cache;

    public ImageCacheService(int capacity = 16)
    {
        _cache = new LruCache<string, BitmapSource>(capacity);
    }

    public BitmapSource LoadImage(string filePath)
    {
        string fullPath = Path.GetFullPath(filePath);
        if (_cache.TryGet(fullPath, out var cached) && cached is not null)
        {
            return cached;
        }

        using var span = ViewerTelemetry.StartSpan("ImageCacheService.LoadImage", Path.GetFileName(fullPath));
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.UriSource = new Uri(fullPath, UriKind.Absolute);
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile | BitmapCreateOptions.IgnoreImageCache;
        bitmap.EndInit();
        bitmap.Freeze();

        _cache.Set(fullPath, bitmap);
        return bitmap;
    }

    public CacheStats GetStats() => _cache.GetStats();

    public void Invalidate(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;
        string fullPath = Path.GetFullPath(filePath);
        _cache.Remove(fullPath);
    }

    public void Clear() => _cache.Clear();
}
