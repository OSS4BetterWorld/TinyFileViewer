using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.ImageProcessing.Operations;

/// <summary>Op 1: Crop to a rectangular region.</summary>
public sealed class CropOperation : IImageOperation
{
    public string Id => "crop";
    public string DisplayName => "Crop";
    public ImageOperationCategory Category => ImageOperationCategory.Geometry;
    public string Description => "Crop image to the selected region or specified rectangle.";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        if (!options.Region.HasValue || options.Region.Value.IsEmpty)
        {
            return source.Clone();
        }

        var rect = options.Region.Value.ClampToBounds(source.Width, source.Height);
        if (rect.IsEmpty)
        {
            return source.Clone();
        }

        byte[] dst = new byte[rect.Width * rect.Height * 4];
        int srcStride = source.Stride;
        int dstStride = rect.Width * 4;

        for (int y = 0; y < rect.Height; y++)
        {
            int srcOffset = (rect.Y + y) * srcStride + rect.X * 4;
            int dstOffset = y * dstStride;
            Buffer.BlockCopy(source.Pixels, srcOffset, dst, dstOffset, dstStride);
        }

        return new RawImageBuffer(rect.Width, rect.Height, dst, source.DpiX, source.DpiY);
    }
}

/// <summary>Op 2: Bilinear Resize.</summary>
public sealed class ResizeOperation : IImageOperation
{
    public string Id => "resize";
    public string DisplayName => "Resize";
    public ImageOperationCategory Category => ImageOperationCategory.Geometry;
    public string Description => "Resize image dimensions using smooth bilinear interpolation.";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        int targetW = options.TargetWidth;
        int targetH = options.TargetHeight;

        if (targetW <= 0 && targetH <= 0)
        {
            return source.Clone();
        }

        if (targetW <= 0)
        {
            targetW = Math.Max(1, (int)Math.Round(source.Width * (targetH / (double)source.Height)));
        }
        else if (targetH <= 0)
        {
            targetH = Math.Max(1, (int)Math.Round(source.Height * (targetW / (double)source.Width)));
        }

        targetW = Math.Clamp(targetW, 1, 16384);
        targetH = Math.Clamp(targetH, 1, 16384);

        if (targetW == source.Width && targetH == source.Height)
        {
            return source.Clone();
        }

        byte[] dst = new byte[targetW * targetH * 4];
        double scaleX = source.Width / (double)targetW;
        double scaleY = source.Height / (double)targetH;

        Parallel.For(0, targetH, y =>
        {
            double sy = (y + 0.5) * scaleY - 0.5;
            int rowStart = y * targetW * 4;
            for (int x = 0; x < targetW; x++)
            {
                double sx = (x + 0.5) * scaleX - 0.5;
                var (b, g, r, a) = PixelMathHelpers.SampleBilinear(source, sx, sy);
                int idx = rowStart + x * 4;
                dst[idx] = b;
                dst[idx + 1] = g;
                dst[idx + 2] = r;
                dst[idx + 3] = a;
            }
        });

        return new RawImageBuffer(targetW, targetH, dst, source.DpiX, source.DpiY);
    }
}

/// <summary>Op 3: Lossless exact 90° CW / 90° CCW / 180° rotation.</summary>
public sealed class Rotate90Operation : IImageOperation
{
    public string Id => "rotate_90";
    public string DisplayName => "Rotate 90° / 180°";
    public ImageOperationCategory Category => ImageOperationCategory.Geometry;
    public string Description => "Exact lossless pixel rotation in 90-degree increments.";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        int snapped = ((int)Math.Round(options.Degrees / 90.0) * 90 % 360 + 360) % 360;
        if (snapped == 0)
        {
            return source.Clone();
        }

        int sw = source.Width;
        int sh = source.Height;
        int dw = snapped == 180 ? sw : sh;
        int dh = snapped == 180 ? sh : sw;

        byte[] src = source.Pixels;
        byte[] dst = new byte[dw * dh * 4];

        for (int y = 0; y < sh; y++)
        {
            for (int x = 0; x < sw; x++)
            {
                int dx, dy;
                if (snapped == 90)
                {
                    dx = sh - 1 - y;
                    dy = x;
                }
                else if (snapped == 180)
                {
                    dx = sw - 1 - x;
                    dy = sh - 1 - y;
                }
                else // 270 (90 CCW)
                {
                    dx = y;
                    dy = sw - 1 - x;
                }

                int sIdx = (y * sw + x) * 4;
                int dIdx = (dy * dw + dx) * 4;
                dst[dIdx] = src[sIdx];
                dst[dIdx + 1] = src[sIdx + 1];
                dst[dIdx + 2] = src[sIdx + 2];
                dst[dIdx + 3] = src[sIdx + 3];
            }
        }

        return new RawImageBuffer(dw, dh, dst, source.DpiX, source.DpiY);
    }
}

/// <summary>Op 4: Free arbitrary angle rotation with expanded transparent canvas.</summary>
public sealed class RotateFreeOperation : IImageOperation
{
    public string Id => "rotate_free";
    public string DisplayName => "Rotate Angle";
    public ImageOperationCategory Category => ImageOperationCategory.Geometry;
    public string Description => "Rotate by any angle (-180° to +180°) with bilinear interpolation.";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        double angle = options.Degrees % 360.0;
        if (Math.Abs(angle) < 1e-4)
        {
            return source.Clone();
        }

        double rad = angle * Math.PI / 180.0;
        double cos = Math.Cos(rad);
        double sin = Math.Sin(rad);

        int sw = source.Width;
        int sh = source.Height;
        int dw = Math.Max(1, (int)Math.Ceiling(Math.Abs(sw * cos) + Math.Abs(sh * sin)));
        int dh = Math.Max(1, (int)Math.Ceiling(Math.Abs(sw * sin) + Math.Abs(sh * cos)));

        double srcCx = (sw - 1) * 0.5;
        double srcCy = (sh - 1) * 0.5;
        double dstCx = (dw - 1) * 0.5;
        double dstCy = (dh - 1) * 0.5;

        ImageColor fill = ImageColor.TryParseHex(options.ColorHex, out var parsed)
            ? parsed
            : ImageColor.Transparent;

        byte[] dst = new byte[dw * dh * 4];

        Parallel.For(0, dh, y =>
        {
            double dy = y - dstCy;
            int rowStart = y * dw * 4;
            for (int x = 0; x < dw; x++)
            {
                double dx = x - dstCx;
                // Inverse rotation mapping destination back to source
                double sx = dx * cos + dy * sin + srcCx;
                double sy = -dx * sin + dy * cos + srcCy;

                int idx = rowStart + x * 4;
                if (sx < -0.5 || sx > sw - 0.5 || sy < -0.5 || sy > sh - 0.5)
                {
                    dst[idx] = fill.B;
                    dst[idx + 1] = fill.G;
                    dst[idx + 2] = fill.R;
                    dst[idx + 3] = fill.A;
                }
                else
                {
                    var (b, g, r, a) = PixelMathHelpers.SampleBilinear(source, sx, sy);
                    dst[idx] = b;
                    dst[idx + 1] = g;
                    dst[idx + 2] = r;
                    dst[idx + 3] = a;
                }
            }
        });

        return new RawImageBuffer(dw, dh, dst, source.DpiX, source.DpiY);
    }
}

/// <summary>Op 5: Horizontal or Vertical Flip.</summary>
public sealed class FlipOperation : IImageOperation
{
    public string Id => "flip";
    public string DisplayName => "Flip";
    public ImageOperationCategory Category => ImageOperationCategory.Geometry;
    public string Description => "Mirror image horizontally or vertically.";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        int w = source.Width;
        int h = source.Height;
        byte[] src = source.Pixels;
        byte[] dst = new byte[src.Length];

        if (options.FlipHorizontal)
        {
            for (int y = 0; y < h; y++)
            {
                int row = y * w * 4;
                for (int x = 0; x < w; x++)
                {
                    int sIdx = row + x * 4;
                    int dIdx = row + (w - 1 - x) * 4;
                    dst[dIdx] = src[sIdx];
                    dst[dIdx + 1] = src[sIdx + 1];
                    dst[dIdx + 2] = src[sIdx + 2];
                    dst[dIdx + 3] = src[sIdx + 3];
                }
            }
        }
        else
        {
            int stride = source.Stride;
            for (int y = 0; y < h; y++)
            {
                Buffer.BlockCopy(src, y * stride, dst, (h - 1 - y) * stride, stride);
            }
        }

        return new RawImageBuffer(w, h, dst, source.DpiX, source.DpiY);
    }
}
