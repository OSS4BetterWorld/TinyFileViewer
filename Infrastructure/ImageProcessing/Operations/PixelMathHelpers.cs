using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.ImageProcessing.Operations;

internal static class PixelMathHelpers
{
    public static byte ClampByte(int v) => (byte)Math.Clamp(v, 0, 255);
    public static byte ClampByte(double v) => (byte)Math.Clamp((int)Math.Round(v), 0, 255);

    public static (double H, double S, double L) RgbToHsl(byte rByte, byte gByte, byte bByte)
    {
        double r = rByte / 255.0;
        double g = gByte / 255.0;
        double b = bByte / 255.0;

        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double l = (max + min) * 0.5;

        if (Math.Abs(max - min) < 1e-9)
        {
            return (0.0, 0.0, l);
        }

        double d = max - min;
        double s = l > 0.5 ? d / (2.0 - max - min) : d / (max + min);

        double h;
        if (max == r)
        {
            h = (g - b) / d + (g < b ? 6.0 : 0.0);
        }
        else if (max == g)
        {
            h = (b - r) / d + 2.0;
        }
        else
        {
            h = (r - g) / d + 4.0;
        }

        return (h * 60.0, s, l);
    }

    public static (byte R, byte G, byte B) HslToRgb(double h, double s, double l)
    {
        h = ((h % 360.0) + 360.0) % 360.0;
        s = Math.Clamp(s, 0.0, 1.0);
        l = Math.Clamp(l, 0.0, 1.0);

        if (s <= 1e-9)
        {
            byte gray = ClampByte(l * 255.0);
            return (gray, gray, gray);
        }

        double q = l < 0.5 ? l * (1.0 + s) : l + s - l * s;
        double p = 2.0 * l - q;
        double hk = h / 360.0;

        double r = HueToRgb(p, q, hk + 1.0 / 3.0);
        double g = HueToRgb(p, q, hk);
        double b = HueToRgb(p, q, hk - 1.0 / 3.0);

        return (ClampByte(r * 255.0), ClampByte(g * 255.0), ClampByte(b * 255.0));
    }

    private static double HueToRgb(double p, double q, double t)
    {
        if (t < 0.0) t += 1.0;
        if (t > 1.0) t -= 1.0;
        if (t < 1.0 / 6.0) return p + (q - p) * 6.0 * t;
        if (t < 0.5) return q;
        if (t < 2.0 / 3.0) return p + (q - p) * (2.0 / 3.0 - t) * 6.0;
        return p;
    }

    /// <summary>
    /// Perceptual redmean color distance scaled approximately to [0..255].
    /// </summary>
    public static double ColorDistance(byte r1, byte g1, byte b1, byte r2, byte g2, byte b2)
    {
        double rMean = (r1 + r2) * 0.5;
        double dr = r1 - r2;
        double dg = g1 - g2;
        double db = b1 - b2;
        double weighted = (2.0 + rMean / 256.0) * dr * dr + 4.0 * dg * dg + (2.0 + (255.0 - rMean) / 256.0) * db * db;
        return Math.Sqrt(weighted / 9.0);
    }

    /// <summary>
    /// Alpha-aware bilinear sampling from a BGRA32 buffer.
    /// </summary>
    public static (byte B, byte G, byte R, byte A) SampleBilinear(RawImageBuffer src, double sx, double sy)
    {
        int x0 = (int)Math.Floor(sx);
        int y0 = (int)Math.Floor(sy);
        int x1 = Math.Min(x0 + 1, src.Width - 1);
        int y1 = Math.Min(y0 + 1, src.Height - 1);
        x0 = Math.Clamp(x0, 0, src.Width - 1);
        y0 = Math.Clamp(y0, 0, src.Height - 1);

        double fx = Math.Clamp(sx - x0, 0.0, 1.0);
        double fy = Math.Clamp(sy - y0, 0.0, 1.0);

        double w00 = (1.0 - fx) * (1.0 - fy);
        double w10 = fx * (1.0 - fy);
        double w01 = (1.0 - fx) * fy;
        double w11 = fx * fy;

        byte[] p = src.Pixels;
        int w = src.Width;
        int i00 = (y0 * w + x0) * 4;
        int i10 = (y0 * w + x1) * 4;
        int i01 = (y1 * w + x0) * 4;
        int i11 = (y1 * w + x1) * 4;

        double a00 = p[i00 + 3], a10 = p[i10 + 3], a01 = p[i01 + 3], a11 = p[i11 + 3];
        double outA = a00 * w00 + a10 * w10 + a01 * w01 + a11 * w11;
        if (outA < 0.5)
        {
            return (0, 0, 0, 0);
        }

        // Premultiplied interpolation avoids dark fringes near transparent boundaries
        double wb = p[i00] * a00 * w00 + p[i10] * a10 * w10 + p[i01] * a01 * w01 + p[i11] * a11 * w11;
        double wg = p[i00 + 1] * a00 * w00 + p[i10 + 1] * a10 * w10 + p[i01 + 1] * a01 * w01 + p[i11 + 1] * a11 * w11;
        double wr = p[i00 + 2] * a00 * w00 + p[i10 + 2] * a10 * w10 + p[i01 + 2] * a01 * w01 + p[i11 + 2] * a11 * w11;

        return (ClampByte(wb / outA), ClampByte(wg / outA), ClampByte(wr / outA), ClampByte(outA));
    }

    public static ImageRegion ResolveRegion(RawImageBuffer source, ImageRegion? region)
    {
        if (!region.HasValue || region.Value.IsEmpty)
        {
            return new ImageRegion(0, 0, source.Width, source.Height);
        }

        var clamped = region.Value.ClampToBounds(source.Width, source.Height);
        return clamped.IsEmpty ? new ImageRegion(0, 0, source.Width, source.Height) : clamped;
    }
}
