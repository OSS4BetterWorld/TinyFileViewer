namespace TinyFileViewer.Domain;

/// <summary>
/// Represents a rectangular region in source image pixel coordinates.
/// </summary>
public readonly record struct ImageRegion(int X, int Y, int Width, int Height)
{
    public bool IsEmpty => Width <= 0 || Height <= 0;

    public ImageRegion ClampToBounds(int imageWidth, int imageHeight)
    {
        if (imageWidth <= 0 || imageHeight <= 0)
        {
            return new ImageRegion(0, 0, 0, 0);
        }

        int x = Math.Clamp(X, 0, imageWidth);
        int y = Math.Clamp(Y, 0, imageHeight);
        int right = Math.Clamp(X + Width, 0, imageWidth);
        int bottom = Math.Clamp(Y + Height, 0, imageHeight);

        return new ImageRegion(x, y, Math.Max(0, right - x), Math.Max(0, bottom - y));
    }
}

/// <summary>
/// Snapshot of LRU cache performance metrics.
/// </summary>
public sealed record CacheStats(long Hits, long Misses, int CachedPages, int Capacity)
{
    public double HitRate => (Hits + Misses) == 0 ? 0.0 : (double)Hits / (Hits + Misses);
}

/// <summary>
/// Describes an available UI theme.
/// </summary>
public sealed record ThemeInfo(
    string Name,
    string DisplayName,
    string SourceUriOrPath,
    bool IsBuiltIn);
