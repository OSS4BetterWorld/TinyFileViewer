using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.ImageProcessing.Operations;

/// <summary>
/// Op 6: Smart Background Removal supporting Edge Flood-Fill (or clicked seed) and Global Color Key with edge feathering.
/// </summary>
public sealed class RemoveBackgroundOperation : IImageOperation
{
    public string Id => "remove_bg";
    public string DisplayName => "Remove Background";
    public ImageOperationCategory Category => ImageOperationCategory.Background;
    public string Description => "Remove solid/near-solid background via border flood-fill or global color key with soft edge feathering.";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        int w = source.Width;
        int h = source.Height;
        var result = source.Clone();
        byte[] px = result.Pixels;

        ImageColor targetColor = ResolveTargetColor(source, options);
        double tolerance = Math.Clamp(options.Tolerance, 0.0, 200.0);
        int feather = Math.Clamp(options.Feather, 0, 10);

        if (!options.UseFloodFill)
        {
            // Global Color Key across all pixels (clears enclosed holes like letters O, A, P)
            double softBand = feather * 6.0;
            Parallel.For(0, h, y =>
            {
                int rowStart = y * w * 4;
                for (int x = 0; x < w; x++)
                {
                    int idx = rowStart + x * 4;
                    byte a = px[idx + 3];
                    if (a == 0) continue;

                    double dist = PixelMathHelpers.ColorDistance(px[idx + 2], px[idx + 1], px[idx], targetColor.R, targetColor.G, targetColor.B);
                    if (dist <= tolerance)
                    {
                        px[idx + 3] = 0;
                    }
                    else if (softBand > 0 && dist < tolerance + softBand)
                    {
                        double factor = (dist - tolerance) / softBand;
                        px[idx + 3] = PixelMathHelpers.ClampByte(a * factor);
                    }
                }
            });

            return result;
        }

        // Edge / Seed BFS Flood-Fill
        bool[] removed = new bool[w * h];
        var queue = new Queue<int>(Math.Min(w * h, 4096));

        void TryEnqueue(int x, int y)
        {
            int pos = y * w + x;
            if (removed[pos]) return;

            int idx = pos * 4;
            if (px[idx + 3] == 0)
            {
                removed[pos] = true;
                queue.Enqueue(pos);
                return;
            }

            double dist = PixelMathHelpers.ColorDistance(px[idx + 2], px[idx + 1], px[idx], targetColor.R, targetColor.G, targetColor.B);
            if (dist <= tolerance)
            {
                removed[pos] = true;
                queue.Enqueue(pos);
            }
        }

        if (options.SeedX >= 0 && options.SeedX < w && options.SeedY >= 0 && options.SeedY < h)
        {
            TryEnqueue(options.SeedX, options.SeedY);
        }
        else
        {
            for (int x = 0; x < w; x++)
            {
                TryEnqueue(x, 0);
                if (h > 1) TryEnqueue(x, h - 1);
            }
            for (int y = 1; y < h - 1; y++)
            {
                TryEnqueue(0, y);
                if (w > 1) TryEnqueue(w - 1, y);
            }
        }

        while (queue.Count > 0)
        {
            int pos = queue.Dequeue();
            int x = pos % w;
            int y = pos / w;

            if (x > 0) TryEnqueue(x - 1, y);
            if (x + 1 < w) TryEnqueue(x + 1, y);
            if (y > 0) TryEnqueue(x, y - 1);
            if (y + 1 < h) TryEnqueue(x, y + 1);
        }

        // Apply zero alpha to removed pixels
        for (int pos = 0; pos < removed.Length; pos++)
        {
            if (removed[pos])
            {
                px[pos * 4 + 3] = 0;
            }
        }

        // Optional soft edge feathering on boundary pixels within `feather` steps of removed background
        if (feather > 0)
        {
            int[] distMap = new int[w * h];
            Array.Fill(distMap, int.MaxValue);
            var edgeQueue = new Queue<int>();

            for (int pos = 0; pos < removed.Length; pos++)
            {
                if (removed[pos])
                {
                    distMap[pos] = 0;
                    edgeQueue.Enqueue(pos);
                }
            }

            while (edgeQueue.Count > 0)
            {
                int pos = edgeQueue.Dequeue();
                int nextD = distMap[pos] + 1;
                if (nextD > feather) continue;

                int x = pos % w;
                int y = pos / w;

                void VisitNeighbor(int nx, int ny)
                {
                    int nPos = ny * w + nx;
                    if (distMap[nPos] > nextD)
                    {
                        distMap[nPos] = nextD;
                        edgeQueue.Enqueue(nPos);
                    }
                }

                if (x > 0) VisitNeighbor(x - 1, y);
                if (x + 1 < w) VisitNeighbor(x + 1, y);
                if (y > 0) VisitNeighbor(x, y - 1);
                if (y + 1 < h) VisitNeighbor(x, y + 1);
            }

            double softColorBand = Math.Max(12.0, tolerance * 0.5 + feather * 5.0);
            for (int pos = 0; pos < distMap.Length; pos++)
            {
                int d = distMap[pos];
                if (d >= 1 && d <= feather)
                {
                    int idx = pos * 4;
                    byte origA = px[idx + 3];
                    if (origA == 0) continue;

                    double colorDist = PixelMathHelpers.ColorDistance(px[idx + 2], px[idx + 1], px[idx], targetColor.R, targetColor.G, targetColor.B);
                    double spatialFactor = d / (double)(feather + 1);
                    double colorFactor = Math.Clamp((colorDist - tolerance) / softColorBand, 0.0, 1.0);
                    double alphaScale = Math.Max(spatialFactor, colorFactor);
                    px[idx + 3] = PixelMathHelpers.ClampByte(origA * alphaScale);
                }
            }
        }

        return result;
    }

    private static ImageColor ResolveTargetColor(RawImageBuffer source, ImageOperationOptions options)
    {
        if (ImageColor.TryParseHex(options.ColorHex, out var explicitColor))
        {
            return explicitColor;
        }

        if (options.SeedX >= 0 && options.SeedX < source.Width &&
            options.SeedY >= 0 && options.SeedY < source.Height)
        {
            return source.GetPixel(options.SeedX, options.SeedY);
        }

        // Sample the 4 corners and average non-transparent ones
        ImageColor[] corners =
        [
            source.GetPixel(0, 0),
            source.GetPixel(source.Width - 1, 0),
            source.GetPixel(0, source.Height - 1),
            source.GetPixel(source.Width - 1, source.Height - 1)
        ];

        int sumR = 0, sumG = 0, sumB = 0, count = 0;
        foreach (var c in corners)
        {
            if (c.A > 0)
            {
                sumR += c.R;
                sumG += c.G;
                sumB += c.B;
                count++;
            }
        }

        return count == 0
            ? ImageColor.White
            : new ImageColor((byte)(sumR / count), (byte)(sumG / count), (byte)(sumB / count), 255);
    }
}

/// <summary>Op 7: Composite transparent pixels onto a solid background color.</summary>
public sealed class FillBackgroundOperation : IImageOperation
{
    public string Id => "fill_bg";
    public string DisplayName => "Fill Background";
    public ImageOperationCategory Category => ImageOperationCategory.Background;
    public string Description => "Flatten transparent areas onto a chosen solid background color.";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        ImageColor bg = ImageColor.TryParseHex(options.ColorHex, out var parsed) ? parsed : ImageColor.White;
        var result = source.Clone();
        byte[] px = result.Pixels;

        for (int i = 0; i < px.Length; i += 4)
        {
            int a = px[i + 3];
            if (a == 255) continue;
            int inv = 255 - a;
            px[i] = (byte)((px[i] * a + bg.B * inv) / 255);
            px[i + 1] = (byte)((px[i + 1] * a + bg.G * inv) / 255);
            px[i + 2] = (byte)((px[i + 2] * a + bg.R * inv) / 255);
            px[i + 3] = 255;
        }

        return result;
    }
}

/// <summary>Op 8: Add a solid border / frame around the image.</summary>
public sealed class AddBorderOperation : IImageOperation
{
    public string Id => "add_border";
    public string DisplayName => "Add Border";
    public ImageOperationCategory Category => ImageOperationCategory.Background;
    public string Description => "Add a solid colored frame of specified pixel thickness around the image.";

    public RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options)
    {
        int t = Math.Clamp(options.BorderThickness, 1, 500);
        ImageColor borderColor = ImageColor.TryParseHex(options.ColorHex, out var parsed) ? parsed : ImageColor.White;

        int dw = source.Width + t * 2;
        int dh = source.Height + t * 2;
        var dst = RawImageBuffer.CreateSolid(dw, dh, borderColor, source.DpiX, source.DpiY);

        int srcStride = source.Stride;
        int dstStride = dst.Stride;
        for (int y = 0; y < source.Height; y++)
        {
            Buffer.BlockCopy(source.Pixels, y * srcStride, dst.Pixels, (y + t) * dstStride + t * 4, srcStride);
        }

        return dst;
    }
}
