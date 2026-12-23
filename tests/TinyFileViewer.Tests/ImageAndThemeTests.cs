using System.IO;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Themes;

namespace TinyFileViewer.Tests;

public class ImageAndThemeTests : IDisposable
{
    private readonly string _tempDir;

    public ImageAndThemeTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TinyFileViewerMiscTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void ImageRegionCalculator_ScalesAndClampsCoordinates()
    {
        // Displayed at 500x250 for a 1000x500 source image (2x scale)
        var region = ImageRegionCalculator.FromDisplayCoordinates(
            startX: 100,
            startY: 50,
            endX: 250,
            endY: 150,
            renderedWidth: 500,
            renderedHeight: 250,
            sourcePixelWidth: 1000,
            sourcePixelHeight: 500);

        Assert.Equal(new ImageRegion(200, 100, 300, 200), region);

        // Out-of-bounds drag gets clamped
        var clamped = ImageRegionCalculator.FromDisplayCoordinates(
            startX: 600,
            startY: -20,
            endX: 400,
            endY: 100,
            renderedWidth: 500,
            renderedHeight: 250,
            sourcePixelWidth: 1000,
            sourcePixelHeight: 500);

        Assert.Equal(800, clamped.X);
        Assert.Equal(0, clamped.Y);
        Assert.Equal(200, clamped.Width);
        Assert.Equal(200, clamped.Height);
    }

    [Theory]
    [InlineData("readme.md", FileKind.Markdown)]
    [InlineData("data.csv", FileKind.Csv)]
    [InlineData("data.tsv", FileKind.Csv)]
    [InlineData("photo.png", FileKind.Image)]
    [InlineData("photo.JPG", FileKind.Image)]
    [InlineData("notes.txt", FileKind.Text)]
    public void FileTypeDetector_DetectsExpectedKind(string fileName, FileKind expected)
    {
        var detector = new FileTypeDetector();
        Assert.Equal(expected, detector.Detect(fileName));
    }

    [Fact]
    public void ThemeManager_SupportsDarkLightAndCustomThemes()
    {
        var manager = new ThemeManager();
        Assert.Equal("Dark", manager.CurrentTheme.Name);
        Assert.Contains(manager.AvailableThemes, t => t.Name == "Light");

        manager.ApplyTheme("Light");
        Assert.Equal("Light", manager.CurrentTheme.Name);

        string customPath = Path.Combine(_tempDir, "Ocean.xaml");
        File.WriteAllText(customPath, "<ResourceDictionary xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"/>");
        var custom = manager.RegisterCustomTheme("Ocean", "Ocean Blue", customPath);

        Assert.False(custom.IsBuiltIn);
        manager.ApplyTheme("Ocean");
        Assert.Equal("Ocean", manager.CurrentTheme.Name);
    }

    [Fact]
    public void DarkAndLightThemes_DefineDataGridHeaderBgColor_AndDarkIsDarkerThanBgPrimary()
    {
        string darkPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", "Presentation", "Themes", "DarkTheme.xaml"));
        string lightPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", "Presentation", "Themes", "LightTheme.xaml"));

        var darkXml = System.Xml.Linq.XDocument.Load(darkPath);
        var lightXml = System.Xml.Linq.XDocument.Load(lightPath);
        System.Xml.Linq.XNamespace xNs = "http://schemas.microsoft.com/winfx/2006/xaml";

        string? FindColor(System.Xml.Linq.XDocument doc, string key) =>
            doc.Descendants()
               .FirstOrDefault(e => e.Name.LocalName == "Color" && (string?)e.Attribute(xNs + "Key") == key)
               ?.Value;

        string? darkHeaderHex = FindColor(darkXml, "DataGridHeaderBgColor");
        string? darkBgPrimaryHex = FindColor(darkXml, "BgPrimaryColor");
        string? lightHeaderHex = FindColor(lightXml, "DataGridHeaderBgColor");

        Assert.NotNull(darkHeaderHex);
        Assert.NotNull(darkBgPrimaryHex);
        Assert.NotNull(lightHeaderHex);

        static int ChannelSum(string hex)
        {
            hex = hex.TrimStart('#');
            return Convert.ToInt32(hex[0..2], 16)
                 + Convert.ToInt32(hex[2..4], 16)
                 + Convert.ToInt32(hex[4..6], 16);
        }

        Assert.True(ChannelSum(darkHeaderHex!) < ChannelSum(darkBgPrimaryHex!),
            $"Expected Dark DataGridHeaderBgColor ({darkHeaderHex}) to be darker than BgPrimaryColor ({darkBgPrimaryHex}).");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
