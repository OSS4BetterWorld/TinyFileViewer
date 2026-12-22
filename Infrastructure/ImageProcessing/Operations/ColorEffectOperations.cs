using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.ImageProcessing.Operations;

/// <summary>Op 16: Rec. 709 Perceptual Luminance Grayscale.</summary>
public sealed class GrayscaleOperation : IImageOperation
{
    public string Id => "grayscale";
    public string DisplayName => "Grayscale";
    public ImageOperationCategory Category => ImageOperationCategory.ColorEffects;
    public string Description => "Convert image to perceptual Rec. 709 grayscale.";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        var result = source.Clone();
        byte[] px = result.Pixels;

        for (int i = 0; i < px.Length; i += 4)
        {
            byte y = PixelMathHelpers.ClampByte(0.2126 * px[i + 2] + 0.7152 * px[i + 1] + 0.0722 * px[i]);
            px[i] = y;
            px[i + 1] = y;
            px[i + 2] = y;
        }

        return result;
    }
}

/// <summary>Op 17: Warm vintage Sepia tone with adjustable intensity (0..100%).</summary>
public sealed class SepiaOperation : IImageOperation
{
    public string Id => "sepia";
    public string DisplayName => "Sepia";
    public ImageOperationCategory Category => ImageOperationCategory.ColorEffects;
    public string Description => "Apply classic warm sepia tone effect (0–100% intensity).";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        double intensity = Math.Clamp(options.Amount <= 0 ? 100.0 : options.Amount, 0.0, 100.0) / 100.0;
        double inv = 1.0 - intensity;
        var result = source.Clone();
        byte[] px = result.Pixels;

        for (int i = 0; i < px.Length; i += 4)
        {
            byte b = px[i];
            byte g = px[i + 1];
            byte r = px[i + 2];

            double sr = Math.Min(255.0, 0.393 * r + 0.769 * g + 0.189 * b);
            double sg = Math.Min(255.0, 0.349 * r + 0.686 * g + 0.168 * b);
            double sb = Math.Min(255.0, 0.272 * r + 0.534 * g + 0.131 * b);

            px[i] = PixelMathHelpers.ClampByte(b * inv + sb * intensity);
            px[i + 1] = PixelMathHelpers.ClampByte(g * inv + sg * intensity);
            px[i + 2] = PixelMathHelpers.ClampByte(r * inv + sr * intensity);
        }

        return result;
    }
}

/// <summary>Op 18: Invert RGB colors (Negative) while preserving alpha.</summary>
public sealed class InvertColorsOperation : IImageOperation
{
    public string Id => "invert";
    public string DisplayName => "Invert Colors";
    public ImageOperationCategory Category => ImageOperationCategory.ColorEffects;
    public string Description => "Invert RGB color channels to create a negative while preserving transparency.";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        var result = source.Clone();
        byte[] px = result.Pixels;

        for (int i = 0; i < px.Length; i += 4)
        {
            px[i] = (byte)(255 - px[i]);
            px[i + 1] = (byte)(255 - px[i + 1]);
            px[i + 2] = (byte)(255 - px[i + 2]);
        }

        return result;
    }
}
