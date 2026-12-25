using System.Windows;
using System.Windows.Controls;
using TinyFileViewer.Presentation.Controls;

namespace TinyFileViewer.Tests;

public class LineWrapModeTests
{
    [Fact]
    public void TextFileViewerControl_ToggleLineWrap_UpdatesViewerAndEditorState()
    {
        RunOnStaThread(() =>
        {
            EnsureWpfResourcesLoaded();
            var control = new TextFileViewerControl();

            Assert.Equal(TextWrapping.NoWrap, control.LineTextWrapping);

            bool first = control.ToggleLineWrap();
            Assert.True(first);
            Assert.Equal(TextWrapping.Wrap, control.LineTextWrapping);

            bool second = control.ToggleLineWrap();
            Assert.False(second);
            Assert.Equal(TextWrapping.NoWrap, control.LineTextWrapping);
        });
    }

    [Fact]
    public void FileCompareControl_ToggleLineWrap_UpdatesWrappingAndTrimming()
    {
        RunOnStaThread(() =>
        {
            EnsureWpfResourcesLoaded();
            var control = new FileCompareControl();

            Assert.Equal(TextWrapping.NoWrap, control.DiffTextWrapping);
            Assert.Equal(TextTrimming.CharacterEllipsis, control.DiffTextTrimming);

            bool first = control.ToggleLineWrap();
            Assert.True(first);
            Assert.Equal(TextWrapping.Wrap, control.DiffTextWrapping);
            Assert.Equal(TextTrimming.None, control.DiffTextTrimming);

            bool second = control.ToggleLineWrap();
            Assert.False(second);
            Assert.Equal(TextWrapping.NoWrap, control.DiffTextWrapping);
            Assert.Equal(TextTrimming.CharacterEllipsis, control.DiffTextTrimming);
        });
    }

    private static void EnsureWpfResourcesLoaded()
    {
        if (System.Windows.Application.Current is null)
        {
            _ = new System.Windows.Application();
        }

        var resources = System.Windows.Application.Current!.Resources;
        if (resources.MergedDictionaries.Count == 0)
        {
            resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/TinyFileViewer;component/Presentation/Themes/DarkTheme.xaml", UriKind.Absolute)
            });
            resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/TinyFileViewer;component/Presentation/Themes/ComponentStyles.xaml", UriKind.Absolute)
            });
        }
    }

    private static readonly object StaLock = new();

    private static void RunOnStaThread(Action action)
    {
        lock (StaLock)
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
                throw failure;
            }
        }
    }
}
