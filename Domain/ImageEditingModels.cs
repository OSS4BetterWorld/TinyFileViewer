using System.Globalization;

namespace TinyFileViewer.Domain;

/// <summary>
/// Categories for grouping image editing operations in the UI and registry.
/// </summary>
public enum ImageOperationCategory
{
    Geometry = 0,
    Background = 1,
    ToneAndColor = 2,
    ColorEffects = 3,
    Filters = 4
}

/// <summary>
/// Immutable RGBA color value for pure-domain image editing operations.
/// </summary>
public readonly record struct ImageColor(byte R, byte G, byte B, byte A = 255)
{
    public static ImageColor Transparent => new(0, 0, 0, 0);
    public static ImageColor White => new(255, 255, 255, 255);
    public static ImageColor Black => new(0, 0, 0, 255);

    public string ToHex(bool includeAlpha = false) =>
        includeAlpha ? $"#{A:X2}{R:X2}{G:X2}{B:X2}" : $"#{R:X2}{G:X2}{B:X2}";

    public static bool TryParseHex(string? hex, out ImageColor color)
    {
        color = White;
        if (string.IsNullOrWhiteSpace(hex))
        {
            return false;
        }

        string s = hex.Trim();
        if (s.StartsWith('#'))
        {
            s = s[1..];
        }

        if (s.Length == 3)
        {
            s = $"{s[0]}{s[0]}{s[1]}{s[1]}{s[2]}{s[2]}";
        }

        if (s.Length == 6 &&
            byte.TryParse(s[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte r) &&
            byte.TryParse(s[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte g) &&
            byte.TryParse(s[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
        {
            color = new ImageColor(r, g, b, 255);
            return true;
        }

        if (s.Length == 8 &&
            byte.TryParse(s[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte a) &&
            byte.TryParse(s[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte r8) &&
            byte.TryParse(s[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte g8) &&
            byte.TryParse(s[6..8], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b8))
        {
            color = new ImageColor(r8, g8, b8, a);
            return true;
        }

        return false;
    }
}

/// <summary>
/// Pure-C# BGRA32 pixel buffer (4 bytes per pixel: B, G, R, A) independent of WPF UI threads.
/// </summary>
public sealed class RawImageBuffer
{
    public int Width { get; }
    public int Height { get; }
    public int Stride => Width * 4;
    public byte[] Pixels { get; }
    public double DpiX { get; }
    public double DpiY { get; }

    public RawImageBuffer(int width, int height, byte[] pixels, double dpiX = 96.0, double dpiY = 96.0)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width), "Width must be positive.");
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height), "Height must be positive.");
        ArgumentNullException.ThrowIfNull(pixels);
        if (pixels.Length < width * height * 4)
        {
            throw new ArgumentException($"Pixel array length ({pixels.Length}) is smaller than required ({width * height * 4}).", nameof(pixels));
        }

        Width = width;
        Height = height;
        Pixels = pixels;
        DpiX = dpiX > 0 ? dpiX : 96.0;
        DpiY = dpiY > 0 ? dpiY : 96.0;
    }

    public static RawImageBuffer CreateSolid(int width, int height, ImageColor color, double dpiX = 96.0, double dpiY = 96.0)
    {
        byte[] pixels = new byte[width * height * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = color.B;
            pixels[i + 1] = color.G;
            pixels[i + 2] = color.R;
            pixels[i + 3] = color.A;
        }
        return new RawImageBuffer(width, height, pixels, dpiX, dpiY);
    }

    public RawImageBuffer Clone()
    {
        byte[] copy = new byte[Pixels.Length];
        Buffer.BlockCopy(Pixels, 0, copy, 0, Pixels.Length);
        return new RawImageBuffer(Width, Height, copy, DpiX, DpiY);
    }

    public ImageColor GetPixel(int x, int y)
    {
        int cx = Math.Clamp(x, 0, Width - 1);
        int cy = Math.Clamp(y, 0, Height - 1);
        int idx = (cy * Width + cx) * 4;
        return new ImageColor(Pixels[idx + 2], Pixels[idx + 1], Pixels[idx], Pixels[idx + 3]);
    }

    public void SetPixel(int x, int y, ImageColor color)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return;
        int idx = (y * Width + x) * 4;
        Pixels[idx] = color.B;
        Pixels[idx + 1] = color.G;
        Pixels[idx + 2] = color.R;
        Pixels[idx + 3] = color.A;
    }

    public bool HasTransparency()
    {
        for (int i = 3; i < Pixels.Length; i += 4)
        {
            if (Pixels[i] < 255)
            {
                return true;
            }
        }
        return false;
    }
}

/// <summary>
/// Parameter bag passed to any <c>IImageOperation</c>.
/// </summary>
public sealed record ImageOperationOptions
{
    public static ImageOperationOptions Default { get; } = new();

    /// <summary>Optional target region (used by Crop, or optional region mask for Blur/Sharpen).</summary>
    public ImageRegion? Region { get; init; }

    /// <summary>Target dimensions for Resize.</summary>
    public int TargetWidth { get; init; }
    public int TargetHeight { get; init; }

    /// <summary>Rotation angle in degrees (90, -90, 180 for Rotate90; -180..180 for RotateFree).</summary>
    public double Degrees { get; init; }

    /// <summary>True for horizontal flip, false for vertical flip.</summary>
    public bool FlipHorizontal { get; init; } = true;

    /// <summary>Generic intensity/amount parameter (Brightness/Contrast/Saturation/Temp: -100..100, Hue: -180..180, Sepia: 0..100, Gamma: 0.2..3.0, Sharpen: 0..200).</summary>
    public double Amount { get; init; }

    /// <summary>Blur radius (1..20).</summary>
    public int Radius { get; init; } = 3;

    /// <summary>Color distance tolerance for Remove Background (0..150).</summary>
    public double Tolerance { get; init; } = 32.0;

    /// <summary>Edge feathering softness for Remove Background (0..10).</summary>
    public int Feather { get; init; } = 2;

    /// <summary>True = edge/seed flood-fill; False = global color key across entire image.</summary>
    public bool UseFloodFill { get; init; } = true;

    /// <summary>Optional explicit target color for Remove Background / Fill Background / Add Border.</summary>
    public string? ColorHex { get; init; }

    /// <summary>Optional seed pixel coordinate for Remove Background flood-fill (-1 means auto-sample corners).</summary>
    public int SeedX { get; init; } = -1;
    public int SeedY { get; init; } = -1;

    /// <summary>Border thickness in pixels for Add Border.</summary>
    public int BorderThickness { get; init; } = 12;
}
