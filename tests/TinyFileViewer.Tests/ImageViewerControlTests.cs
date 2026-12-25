using System.IO;
using System.Windows;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.ImageProcessing;
using TinyFileViewer.Infrastructure.Services;
using TinyFileViewer.Presentation.Controls;

namespace TinyFileViewer.Tests;

public class ImageViewerControlTests : IDisposable
{
    private readonly string _tempDir;

    public ImageViewerControlTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TinyFileViewerImageViewerTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void ImageViewerControl_ConstructAndLoadImage_DoesNotThrow()
    {
        RunOnStaThread(() =>
        {
            EnsureAppResourcesLoaded();

            var codec = new WpfImageCodecService();
            var cache = new ImageCacheService(capacity: 4);
            var clipboard = new WpfClipboardService();
            var registry = new ImageOperationRegistry();

            string pngPath = Path.Combine(_tempDir, "sample.png");
            codec.SaveToFile(RawImageBuffer.CreateSolid(8, 8, new ImageColor(40, 120, 220, 255)), pngPath);

            bool previewFiredBeforeLoad = false;
            var viewer = new ImageViewerControl();
            var editor = Assert.IsType<ImageEditorPanelControl>(viewer.FindName("ctrl_image_editor"));
            editor.OperationPreviewRequested += (_, _) => previewFiredBeforeLoad = true;

            var bmp = cache.LoadImage(pngPath);
            viewer.LoadImage(bmp, clipboard, pngPath, registry, codec, cache);

            var surface = Assert.IsType<System.Windows.Controls.Image>(viewer.FindName("img_viewer_surface"));
            Assert.False(previewFiredBeforeLoad);
            Assert.Same(bmp, surface.Source);
        });
    }

    private static void EnsureAppResourcesLoaded()
    {
        if (System.Windows.Application.Current is null)
        {
            var app = new System.Windows.Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/TinyFileViewer;component/Presentation/Themes/DarkTheme.xaml", UriKind.Absolute)
            });
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/TinyFileViewer;component/Presentation/Themes/ComponentStyles.xaml", UriKind.Absolute)
            });
        }
    }

    private static void RunOnStaThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
