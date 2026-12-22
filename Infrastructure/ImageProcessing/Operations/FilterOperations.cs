using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.ImageProcessing.Operations;

/// <summary>Op 19: Separable Gaussian Blur (supports full image or selected region for privacy redaction).</summary>
public sealed class GaussianBlurOperation : IImageOperation
{
    public string Id => "gaussian_blur";
    public string DisplayName => "Gaussian Blur";
    public ImageOperationCategory Category => ImageOperationCategory.Filters;
    public string Description => "Apply smooth separable Gaussian blur to the full image or selected region.";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        int radius = Math.Clamp(options.Radius, 1, 20);
        var region = PixelMathHelpers.ResolveRegion(source, options.Region);
        return ApplySeparableGaussian(source, radius, region);
    }

    internal static RawImageBuffer ApplySeparableGaussian(RawImageBuffer source, int radius, ImageRegion region)
    {
        double[] kernel = BuildGaussianKernel(radius);
        int w = source.Width;
        int h = source.Height;
        byte[] src = source.Pixels;
        byte[] temp = new byte[src.Length];
        Buffer.BlockCopy(src, 0, temp, 0, src.Length);

        int rx0 = region.X;
        int ry0 = region.Y;
        int rx1 = region.X + region.Width;
        int ry1 = region.Y + region.Height;

        // Horizontal pass (expand vertically by radius so vertical pass reads blurred neighbors)
        int hPassY0 = Math.Max(0, ry0 - radius);
        int hPassY1 = Math.Min(h, ry1 + radius);

        Parallel.For(hPassY0, hPassY1, y =>
        {
            int rowStart = y * w * 4;
            for (int x = rx0; x < rx1; x++)
            {
                double sb = 0, sg = 0, sr = 0, sa = 0;
                for (int k = -radius; k <= radius; k++)
                {
                    int sx = Math.Clamp(x + k, 0, w - 1);
                    double weight = kernel[k + radius];
                    int sIdx = rowStart + sx * 4;
                    sb += src[sIdx] * weight;
                    sg += src[sIdx + 1] * weight;
                    sr += src[sIdx + 2] * weight;
                    sa += src[sIdx + 3] * weight;
                }

                int dIdx = rowStart + x * 4;
                temp[dIdx] = PixelMathHelpers.ClampByte(sb);
                temp[dIdx + 1] = PixelMathHelpers.ClampByte(sg);
                temp[dIdx + 2] = PixelMathHelpers.ClampByte(sr);
                temp[dIdx + 3] = PixelMathHelpers.ClampByte(sa);
            }
        });

        byte[] dst = new byte[src.Length];
        Buffer.BlockCopy(src, 0, dst, 0, src.Length);

        // Vertical pass
        Parallel.For(ry0, ry1, y =>
        {
            int rowStart = y * w * 4;
            for (int x = rx0; x < rx1; x++)
            {
                double sb = 0, sg = 0, sr = 0, sa = 0;
                for (int k = -radius; k <= radius; k++)
                {
                    int sy = Math.Clamp(y + k, 0, h - 1);
                    double weight = kernel[k + radius];
                    int sIdx = (sy * w + x) * 4;
                    sb += temp[sIdx] * weight;
                    sg += temp[sIdx + 1] * weight;
                    sr += temp[sIdx + 2] * weight;
                    sa += temp[sIdx + 3] * weight;
                }

                int dIdx = rowStart + x * 4;
                dst[dIdx] = PixelMathHelpers.ClampByte(sb);
                dst[dIdx + 1] = PixelMathHelpers.ClampByte(sg);
                dst[dIdx + 2] = PixelMathHelpers.ClampByte(sr);
                dst[dIdx + 3] = PixelMathHelpers.ClampByte(sa);
            }
        });

        return new RawImageBuffer(w, h, dst, source.DpiX, source.DpiY);
    }

    private static double[] BuildGaussianKernel(int radius)
    {
        double sigma = Math.Max(0.8, radius / 2.0);
        double twoSigmaSq = 2.0 * sigma * sigma;
        double[] kernel = new double[radius * 2 + 1];
        double sum = 0.0;

        for (int i = -radius; i <= radius; i++)
        {
            double val = Math.Exp(-(i * i) / twoSigmaSq);
            kernel[i + radius] = val;
            sum += val;
        }

        for (int i = 0; i < kernel.Length; i++)
        {
            kernel[i] /= sum;
        }

        return kernel;
    }
}

/// <summary>Op 20: Unsharp Mask Sharpening (supports full image or selected region).</summary>
public sealed class SharpenOperation : IImageOperation
{
    public string Id => "sharpen";
    public string DisplayName => "Sharpen";
    public ImageOperationCategory Category => ImageOperationCategory.Filters;
    public string Description => "Enhance edge crispness via unsharp mask (0–200% strength).";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        double strength = Math.Clamp(options.Amount <= 0 ? 60.0 : options.Amount, 0.0, 200.0) / 50.0;
        var region = PixelMathHelpers.ResolveRegion(source, options.Region);
        var blurred = GaussianBlurOperation.ApplySeparableGaussian(source, radius: 1, region);

        var result = source.Clone();
        byte[] dst = result.Pixels;
        byte[] src = source.Pixels;
        byte[] blur = blurred.Pixels;
        int w = source.Width;

        int rx0 = region.X;
        int ry0 = region.Y;
        int rx1 = region.X + region.Width;
        int ry1 = region.Y + region.Height;

        Parallel.For(ry0, ry1, y =>
        {
            int rowStart = y * w * 4;
            for (int x = rx0; x < rx1; x++)
            {
                int idx = rowStart + x * 4;
                dst[idx] = PixelMathHelpers.ClampByte(src[idx] + strength * (src[idx] - blur[idx]));
                dst[idx + 1] = PixelMathHelpers.ClampByte(src[idx + 1] + strength * (src[idx + 1] - blur[idx + 1]));
                dst[idx + 2] = PixelMathHelpers.ClampByte(src[idx + 2] + strength * (src[idx + 2] - blur[idx + 2]));
            }
        });

        return result;
    }
}
