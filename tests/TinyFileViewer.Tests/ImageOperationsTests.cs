using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.ImageProcessing;

namespace TinyFileViewer.Tests;

public class ImageOperationsTests
{
    private readonly ImageOperationRegistry _registry = new();

    [Fact]
    public void Registry_ContainsExactly20DistinctOperations()
    {
        Assert.Equal(20, _registry.All.Count);
        Assert.Equal(20, _registry.All.Select(o => o.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(5, _registry.GetByCategory(ImageOperationCategory.Geometry).Count);
        Assert.Equal(3, _registry.GetByCategory(ImageOperationCategory.Background).Count);
        Assert.Equal(7, _registry.GetByCategory(ImageOperationCategory.ToneAndColor).Count);
        Assert.Equal(3, _registry.GetByCategory(ImageOperationCategory.ColorEffects).Count);
        Assert.Equal(2, _registry.GetByCategory(ImageOperationCategory.Filters).Count);
    }

    // 1. Crop
    [Fact]
    public void Op01_Crop_ExtractsExactRegion()
    {
        var img = RawImageBuffer.CreateSolid(10, 8, ImageColor.Black);
        img.SetPixel(3, 2, new ImageColor(255, 0, 0, 255));

        var cropped = _registry.Execute("crop", img, new ImageOperationOptions { Region = new ImageRegion(2, 1, 4, 3) });

        Assert.Equal(4, cropped.Width);
        Assert.Equal(3, cropped.Height);
        Assert.Equal(new ImageColor(255, 0, 0, 255), cropped.GetPixel(1, 1));
    }

    // 2. Resize
    [Fact]
    public void Op02_Resize_ScalesToRequestedDimensions()
    {
        var img = RawImageBuffer.CreateSolid(20, 10, new ImageColor(10, 120, 200, 255));

        var resized = _registry.Execute("resize", img, new ImageOperationOptions { TargetWidth = 40, TargetHeight = 20 });

        Assert.Equal(40, resized.Width);
        Assert.Equal(20, resized.Height);
        Assert.Equal(new ImageColor(10, 120, 200, 255), resized.GetPixel(20, 10));
    }

    // 3. Rotate 90 / 180
    [Fact]
    public void Op03_Rotate90_SwapsDimensionsAndMapsPixelsLosslessly()
    {
        var img = RawImageBuffer.CreateSolid(4, 2, ImageColor.Black);
        var red = new ImageColor(255, 0, 0, 255);
        img.SetPixel(0, 0, red);

        var cw = _registry.Execute("rotate_90", img, new ImageOperationOptions { Degrees = 90 });
        Assert.Equal(2, cw.Width);
        Assert.Equal(4, cw.Height);
        Assert.Equal(red, cw.GetPixel(1, 0));

        var rot180 = _registry.Execute("rotate_90", img, new ImageOperationOptions { Degrees = 180 });
        Assert.Equal(4, rot180.Width);
        Assert.Equal(2, rot180.Height);
        Assert.Equal(red, rot180.GetPixel(3, 1));

        var ccw = _registry.Execute("rotate_90", img, new ImageOperationOptions { Degrees = -90 });
        Assert.Equal(2, ccw.Width);
        Assert.Equal(4, ccw.Height);
        Assert.Equal(red, ccw.GetPixel(0, 3));
    }

    // 4. Rotate Free Angle
    [Fact]
    public void Op04_RotateFree_ExpandsCanvasWithTransparentCorners()
    {
        var img = RawImageBuffer.CreateSolid(10, 10, new ImageColor(80, 160, 240, 255));

        var rotated = _registry.Execute("rotate_free", img, new ImageOperationOptions { Degrees = 45 });

        Assert.True(rotated.Width > 10 && rotated.Height > 10);
        Assert.Equal(0, rotated.GetPixel(0, 0).A); // transparent corner
        Assert.Equal(255, rotated.GetPixel(rotated.Width / 2, rotated.Height / 2).A); // opaque center
    }

    // 5. Flip
    [Fact]
    public void Op05_Flip_MirrorsHorizontalAndVertical()
    {
        var img = RawImageBuffer.CreateSolid(4, 4, ImageColor.Black);
        var green = new ImageColor(0, 255, 0, 255);
        img.SetPixel(0, 0, green);

        var flipH = _registry.Execute("flip", img, new ImageOperationOptions { FlipHorizontal = true });
        Assert.Equal(green, flipH.GetPixel(3, 0));

        var flipV = _registry.Execute("flip", img, new ImageOperationOptions { FlipHorizontal = false });
        Assert.Equal(green, flipV.GetPixel(0, 3));
    }

    // 6. Remove Background
    [Fact]
    public void Op06_RemoveBackground_FloodFillPreservesInteriorAndGlobalKeyRemovesHoles()
    {
        // White background with a solid red ring containing a white interior hole
        var img = RawImageBuffer.CreateSolid(9, 9, ImageColor.White);
        var red = new ImageColor(220, 20, 20, 255);
        for (int y = 2; y <= 6; y++)
        {
            for (int x = 2; x <= 6; x++)
            {
                bool isBorderOfSquare = x == 2 || x == 6 || y == 2 || y == 6;
                if (isBorderOfSquare) img.SetPixel(x, y, red);
            }
        }

        // Edge Flood-Fill removes outer white but keeps interior white hole (4,4)
        var flood = _registry.Execute("remove_bg", img, new ImageOperationOptions
        {
            UseFloodFill = true,
            Tolerance = 20,
            Feather = 0
        });
        Assert.Equal(0, flood.GetPixel(0, 0).A);
        Assert.Equal(255, flood.GetPixel(2, 2).A);
        Assert.Equal(255, flood.GetPixel(4, 4).A); // interior preserved

        // Global Color Key removes both outer white AND interior white hole
        var global = _registry.Execute("remove_bg", img, new ImageOperationOptions
        {
            UseFloodFill = false,
            ColorHex = "#FFFFFF",
            Tolerance = 20,
            Feather = 0
        });
        Assert.Equal(0, global.GetPixel(0, 0).A);
        Assert.Equal(255, global.GetPixel(2, 2).A);
        Assert.Equal(0, global.GetPixel(4, 4).A); // interior hole removed
    }

    // 7. Fill Background
    [Fact]
    public void Op07_FillBackground_CompositesTransparentPixelsOntoColor()
    {
        var img = RawImageBuffer.CreateSolid(4, 4, ImageColor.Transparent);
        img.SetPixel(1, 1, new ImageColor(255, 0, 0, 255));

        var filled = _registry.Execute("fill_bg", img, new ImageOperationOptions { ColorHex = "#00FF00" });

        Assert.False(filled.HasTransparency());
        Assert.Equal(new ImageColor(0, 255, 0, 255), filled.GetPixel(0, 0));
        Assert.Equal(new ImageColor(255, 0, 0, 255), filled.GetPixel(1, 1));
    }

    // 8. Add Border
    [Fact]
    public void Op08_AddBorder_ExpandsDimensionsWithBorderColor()
    {
        var img = RawImageBuffer.CreateSolid(4, 4, ImageColor.Black);
        var bordered = _registry.Execute("add_border", img, new ImageOperationOptions { BorderThickness = 3, ColorHex = "#FF0000" });

        Assert.Equal(10, bordered.Width);
        Assert.Equal(10, bordered.Height);
        Assert.Equal(new ImageColor(255, 0, 0, 255), bordered.GetPixel(0, 0));
        Assert.Equal(ImageColor.Black, bordered.GetPixel(3, 3));
    }

    // 9. Brightness
    [Fact]
    public void Op09_Brightness_IncreasesAndDecreasesLuminance()
    {
        var img = RawImageBuffer.CreateSolid(2, 2, new ImageColor(100, 100, 100, 255));

        var brighter = _registry.Execute("brightness", img, new ImageOperationOptions { Amount = 50 });
        var darker = _registry.Execute("brightness", img, new ImageOperationOptions { Amount = -50 });

        Assert.True(brighter.GetPixel(0, 0).R > 200);
        Assert.True(darker.GetPixel(0, 0).R < 20);
    }

    // 10. Contrast
    [Fact]
    public void Op10_Contrast_ExpandsDistanceFromMidGray()
    {
        var img = RawImageBuffer.CreateSolid(2, 1, ImageColor.Black);
        img.SetPixel(0, 0, new ImageColor(80, 80, 80, 255));
        img.SetPixel(1, 0, new ImageColor(180, 180, 180, 255));

        var highContrast = _registry.Execute("contrast", img, new ImageOperationOptions { Amount = 50 });

        Assert.True(highContrast.GetPixel(0, 0).R < 80);
        Assert.True(highContrast.GetPixel(1, 0).R > 180);
    }

    // 11. Saturation
    [Fact]
    public void Op11_Saturation_Minus100DesaturatesToGray()
    {
        var img = RawImageBuffer.CreateSolid(2, 2, new ImageColor(255, 60, 30, 255));

        var desat = _registry.Execute("saturation", img, new ImageOperationOptions { Amount = -100 });
        var p = desat.GetPixel(0, 0);

        Assert.Equal(p.R, p.G);
        Assert.Equal(p.G, p.B);
    }

    // 12. Hue Shift
    [Fact]
    public void Op12_HueShift_RotatesRedToGreenAt120Degrees()
    {
        var img = RawImageBuffer.CreateSolid(2, 2, new ImageColor(255, 0, 0, 255));

        var shifted = _registry.Execute("hue_shift", img, new ImageOperationOptions { Amount = 120 });
        var p = shifted.GetPixel(0, 0);

        Assert.True(p.G > 240 && p.R < 15 && p.B < 15);
    }

    // 13. Color Temperature
    [Fact]
    public void Op13_ColorTemperature_WarmRaisesRedAndLowersBlue()
    {
        var img = RawImageBuffer.CreateSolid(2, 2, new ImageColor(128, 128, 128, 255));

        var warm = _registry.Execute("temperature", img, new ImageOperationOptions { Amount = 60 });
        var p = warm.GetPixel(0, 0);

        Assert.True(p.R > 128);
        Assert.True(p.B < 128);
    }

    // 14. Gamma
    [Fact]
    public void Op14_Gamma_Above1BrightensAndBelow1DarkensMidtones()
    {
        var img = RawImageBuffer.CreateSolid(2, 2, new ImageColor(128, 128, 128, 255));

        var bright = _registry.Execute("gamma", img, new ImageOperationOptions { Amount = 2.0 });
        var dark = _registry.Execute("gamma", img, new ImageOperationOptions { Amount = 0.5 });

        Assert.True(bright.GetPixel(0, 0).R > 170);
        Assert.True(dark.GetPixel(0, 0).R < 80);
    }

    // 15. Auto Enhance
    [Fact]
    public void Op15_AutoEnhance_StretchesLowContrastHistogram()
    {
        var img = RawImageBuffer.CreateSolid(20, 1, new ImageColor(100, 100, 100, 255));
        for (int x = 0; x < 10; x++) img.SetPixel(x, 0, new ImageColor(90, 90, 90, 255));
        for (int x = 10; x < 20; x++) img.SetPixel(x, 0, new ImageColor(160, 160, 160, 255));

        var enhanced = _registry.Execute("auto_enhance", img, ImageOperationOptions.Default);

        Assert.Equal(0, enhanced.GetPixel(0, 0).R);
        Assert.Equal(255, enhanced.GetPixel(19, 0).R);
    }

    // 16. Grayscale
    [Fact]
    public void Op16_Grayscale_ProducesEqualRgbChannelsPreservingAlpha()
    {
        var img = RawImageBuffer.CreateSolid(2, 2, new ImageColor(200, 100, 50, 180));

        var gray = _registry.Execute("grayscale", img, ImageOperationOptions.Default);
        var p = gray.GetPixel(0, 0);

        Assert.Equal(p.R, p.G);
        Assert.Equal(p.G, p.B);
        Assert.Equal(180, p.A);
    }

    // 17. Sepia
    [Fact]
    public void Op17_Sepia_ProducesWarmRedDominantTone()
    {
        var img = RawImageBuffer.CreateSolid(2, 2, new ImageColor(120, 120, 120, 255));

        var sepia = _registry.Execute("sepia", img, new ImageOperationOptions { Amount = 100 });
        var p = sepia.GetPixel(0, 0);

        Assert.True(p.R > p.G && p.G > p.B);
    }

    // 18. Invert
    [Fact]
    public void Op18_Invert_InvertsRgbAndDoubleInvertRestoresOriginal()
    {
        var origColor = new ImageColor(40, 100, 210, 150);
        var img = RawImageBuffer.CreateSolid(2, 2, origColor);

        var inverted = _registry.Execute("invert", img, ImageOperationOptions.Default);
        Assert.Equal(new ImageColor(215, 155, 45, 150), inverted.GetPixel(0, 0));

        var restored = _registry.Execute("invert", inverted, ImageOperationOptions.Default);
        Assert.Equal(origColor, restored.GetPixel(0, 0));
    }

    // 19. Gaussian Blur
    [Fact]
    public void Op19_GaussianBlur_SmoothsImpulseAndRespectsOptionalRegion()
    {
        var img = RawImageBuffer.CreateSolid(11, 11, ImageColor.Black);
        img.SetPixel(2, 2, ImageColor.White); // outside region
        img.SetPixel(8, 8, ImageColor.White); // inside region

        var blurred = _registry.Execute("gaussian_blur", img, new ImageOperationOptions
        {
            Radius = 2,
            Region = new ImageRegion(6, 6, 5, 5)
        });

        // Outside region untouched
        Assert.Equal(ImageColor.White, blurred.GetPixel(2, 2));
        // Inside region impulse spread to neighbors
        Assert.True(blurred.GetPixel(8, 8).R < 255);
        Assert.True(blurred.GetPixel(7, 8).R > 0);
    }

    // 20. Sharpen
    [Fact]
    public void Op20_Sharpen_EnhancesEdgeContrast()
    {
        var img = RawImageBuffer.CreateSolid(6, 3, new ImageColor(100, 100, 100, 255));
        for (int y = 0; y < 3; y++)
        {
            for (int x = 3; x < 6; x++)
            {
                img.SetPixel(x, y, new ImageColor(160, 160, 160, 255));
            }
        }

        var sharpened = _registry.Execute("sharpen", img, new ImageOperationOptions { Amount = 100 });

        // Bright side of edge gets brighter, dark side gets darker
        Assert.True(sharpened.GetPixel(2, 1).R < 100);
        Assert.True(sharpened.GetPixel(3, 1).R > 160);
    }
}
