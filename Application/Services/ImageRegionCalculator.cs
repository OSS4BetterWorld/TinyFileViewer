using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Converts UI drag coordinates (in rendered display space) into clamped source pixel coordinates.
/// </summary>
public static class ImageRegionCalculator
{
    public static ImageRegion FromDisplayCoordinates(
        double startX,
        double startY,
        double endX,
        double endY,
        double renderedWidth,
        double renderedHeight,
        int sourcePixelWidth,
        int sourcePixelHeight)
    {
        if (renderedWidth <= 0 || renderedHeight <= 0 || sourcePixelWidth <= 0 || sourcePixelHeight <= 0)
        {
            return new ImageRegion(0, 0, 0, 0);
        }

        double scaleX = sourcePixelWidth / renderedWidth;
        double scaleY = sourcePixelHeight / renderedHeight;

        double minX = Math.Min(startX, endX) * scaleX;
        double minY = Math.Min(startY, endY) * scaleY;
        double maxX = Math.Max(startX, endX) * scaleX;
        double maxY = Math.Max(startY, endY) * scaleY;

        int x = (int)Math.Floor(minX);
        int y = (int)Math.Floor(minY);
        int w = (int)Math.Ceiling(maxX) - x;
        int h = (int)Math.Ceiling(maxY) - y;

        return new ImageRegion(x, y, w, h).ClampToBounds(sourcePixelWidth, sourcePixelHeight);
    }
}
