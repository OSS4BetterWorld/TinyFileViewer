using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.ImageProcessing.Operations;

/// <summary>Op 9: Linear Brightness adjustment (-100..+100).</summary>
public sealed class BrightnessOperation : IImageOperation
{
    public string Id => "brightness";
    public string DisplayName => "Brightness";
    public ImageOperationCategory Category => ImageOperationCategory.ToneAndColor;
    public string Description => "Adjust overall image brightness (-100 to +100).";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        double amount = Math.Clamp(options.Amount, -100.0, 100.0);
        int delta = (int)Math.Round(amount * 2.55);
        byte[] lut = new byte[256];
        for (int i = 0; i < 256; i++) lut[i] = PixelMathHelpers.ClampByte(i + delta);
        return ApplyRgbLut(source, lut, lut, lut);
    }

    internal static RawImageBuffer ApplyRgbLut(RawImageBuffer source, byte[] lutR, byte[] lutG, byte[] lutB)
    {
        var result = source.Clone();
        byte[] px = result.Pixels;
        for (int i = 0; i < px.Length; i += 4)
        {
            px[i] = lutB[px[i]];
            px[i + 1] = lutG[px[i + 1]];
            px[i + 2] = lutR[px[i + 2]];
        }
        return result;
    }
}

/// <summary>Op 10: Midpoint Contrast adjustment (-100..+100).</summary>
public sealed class ContrastOperation : IImageOperation
{
    public string Id => "contrast";
    public string DisplayName => "Contrast";
    public ImageOperationCategory Category => ImageOperationCategory.ToneAndColor;
    public string Description => "Adjust tonal contrast around mid-gray (-100 to +100).";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        double c = Math.Clamp(options.Amount, -100.0, 100.0) * 2.55;
        double factor = (259.0 * (c + 255.0)) / (255.0 * (259.0 - c));
        byte[] lut = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            lut[i] = PixelMathHelpers.ClampByte(factor * (i - 128.0) + 128.0);
        }
        return BrightnessOperation.ApplyRgbLut(source, lut, lut, lut);
    }
}

/// <summary>Op 11: HSL Saturation adjustment (-100..+100).</summary>
public sealed class SaturationOperation : IImageOperation
{
    public string Id => "saturation";
    public string DisplayName => "Saturation";
    public ImageOperationCategory Category => ImageOperationCategory.ToneAndColor;
    public string Description => "Adjust color saturation intensity (-100 to +100).";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        double scale = 1.0 + Math.Clamp(options.Amount, -100.0, 100.0) / 100.0;
        var result = source.Clone();
        byte[] px = result.Pixels;
        int h = result.Height;
        int w = result.Width;

        Parallel.For(0, h, y =>
        {
            int row = y * w * 4;
            for (int x = 0; x < w; x++)
            {
                int idx = row + x * 4;
                var (hue, sat, lum) = PixelMathHelpers.RgbToHsl(px[idx + 2], px[idx + 1], px[idx]);
                var (r, g, b) = PixelMathHelpers.HslToRgb(hue, Math.Clamp(sat * scale, 0.0, 1.0), lum);
                px[idx] = b;
                px[idx + 1] = g;
                px[idx + 2] = r;
            }
        });

        return result;
    }
}

/// <summary>Op 12: HSL Hue Shift (-180°..+180°).</summary>
public sealed class HueShiftOperation : IImageOperation
{
    public string Id => "hue_shift";
    public string DisplayName => "Hue Shift";
    public ImageOperationCategory Category => ImageOperationCategory.ToneAndColor;
    public string Description => "Rotate colors around the hue wheel (-180° to +180°).";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        double shift = Math.Clamp(options.Amount, -180.0, 180.0);
        var result = source.Clone();
        byte[] px = result.Pixels;
        int h = result.Height;
        int w = result.Width;

        Parallel.For(0, h, y =>
        {
            int row = y * w * 4;
            for (int x = 0; x < w; x++)
            {
                int idx = row + x * 4;
                var (hue, sat, lum) = PixelMathHelpers.RgbToHsl(px[idx + 2], px[idx + 1], px[idx]);
                var (r, g, b) = PixelMathHelpers.HslToRgb(hue + shift, sat, lum);
                px[idx] = b;
                px[idx + 1] = g;
                px[idx + 2] = r;
            }
        });

        return result;
    }
}

/// <summary>Op 13: Color Temperature shift (-100 Cool to +100 Warm).</summary>
public sealed class ColorTemperatureOperation : IImageOperation
{
    public string Id => "temperature";
    public string DisplayName => "Color Temperature";
    public ImageOperationCategory Category => ImageOperationCategory.ToneAndColor;
    public string Description => "Shift white balance cooler (blue) or warmer (amber) (-100 to +100).";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        double amount = Math.Clamp(options.Amount, -100.0, 100.0);
        int deltaR = (int)Math.Round(amount * 0.85);
        int deltaG = (int)Math.Round(amount * 0.15);
        int deltaB = (int)Math.Round(-amount * 0.85);

        byte[] lutR = new byte[256];
        byte[] lutG = new byte[256];
        byte[] lutB = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            lutR[i] = PixelMathHelpers.ClampByte(i + deltaR);
            lutG[i] = PixelMathHelpers.ClampByte(i + deltaG);
            lutB[i] = PixelMathHelpers.ClampByte(i + deltaB);
        }

        return BrightnessOperation.ApplyRgbLut(source, lutR, lutG, lutB);
    }
}

/// <summary>Op 14: Non-linear Gamma / Exposure curve (0.2..3.0; >1 brightens, <1 darkens).</summary>
public sealed class GammaOperation : IImageOperation
{
    public string Id => "gamma";
    public string DisplayName => "Gamma / Exposure";
    public ImageOperationCategory Category => ImageOperationCategory.ToneAndColor;
    public string Description => "Apply non-linear gamma curve (0.2 to 3.0; >1.0 brightens midtones).";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        double gamma = options.Amount <= 0 ? 1.0 : Math.Clamp(options.Amount, 0.2, 3.0);
        double invGamma = 1.0 / gamma;
        byte[] lut = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            lut[i] = PixelMathHelpers.ClampByte(Math.Pow(i / 255.0, invGamma) * 255.0);
        }

        return BrightnessOperation.ApplyRgbLut(source, lut, lut, lut);
    }
}

/// <summary>Op 15: Automatic 1%–99% Histogram Contrast Stretch (Auto Levels).</summary>
public sealed class AutoEnhanceOperation : IImageOperation
{
    public string Id => "auto_enhance";
    public string DisplayName => "Auto Enhance";
    public ImageOperationCategory Category => ImageOperationCategory.ToneAndColor;
    public string Description => "Stretch per-channel histograms (1%–99% percentiles) to improve contrast and clarity.";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        int[] histR = new int[256];
        int[] histG = new int[256];
        int[] histB = new int[256];
        byte[] px = source.Pixels;
        int validPixels = 0;

        for (int i = 0; i < px.Length; i += 4)
        {
            if (px[i + 3] == 0) continue;
            histB[px[i]]++;
            histG[px[i + 1]]++;
            histR[px[i + 2]]++;
            validPixels++;
        }

        if (validPixels == 0)
        {
            return source.Clone();
        }

        byte[] lutR = BuildStretchLut(histR, validPixels);
        byte[] lutG = BuildStretchLut(histG, validPixels);
        byte[] lutB = BuildStretchLut(histB, validPixels);

        return BrightnessOperation.ApplyRgbLut(source, lutR, lutG, lutB);
    }

    private static byte[] BuildStretchLut(int[] hist, int total)
    {
        int lowThreshold = (int)(total * 0.01);
        int highThreshold = (int)(total * 0.99);

        int cumulative = 0;
        int minVal = 0;
        for (int i = 0; i < 256; i++)
        {
            cumulative += hist[i];
            if (cumulative > lowThreshold)
            {
                minVal = i;
                break;
            }
        }

        cumulative = 0;
        int maxVal = 255;
        for (int i = 0; i < 256; i++)
        {
            cumulative += hist[i];
            if (cumulative >= highThreshold)
            {
                maxVal = i;
                break;
            }
        }

        byte[] lut = new byte[256];
        if (maxVal <= minVal)
        {
            for (int i = 0; i < 256; i++) lut[i] = (byte)i;
            return lut;
        }

        double span = maxVal - minVal;
        for (int i = 0; i < 256; i++)
        {
            lut[i] = PixelMathHelpers.ClampByte((i - minVal) * 255.0 / span);
        }
        return lut;
    }
}
