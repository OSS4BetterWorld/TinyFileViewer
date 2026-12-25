using System.Windows;
using System.Windows.Controls;
using TinyFileViewer.Presentation.Controls;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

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

    [Fact]
    public void FileCompareControl_SelectDiffRowForLineCompare_DisplaysBothLinesInBottomPanel()
    {
        RunOnStaThread(() =>
        {
            EnsureWpfResourcesLoaded();
            var control = new FileCompareControl();

            Assert.False(control.IsLineComparePanelVisible);

            var row = new TinyFileViewer.Domain.DiffRow(
                LeftLineNumber: 12,
                LeftText: "const value = oldCall(a, b);",
                RightLineNumber: 12,
                RightText: "const value = newCall(a, c);",
                Kind: TinyFileViewer.Domain.DiffLineKind.Modified,
                HunkIndex: 0);

            control.SelectDiffRowForLineCompare(row);

            Assert.True(control.IsLineComparePanelVisible);
            Assert.Equal("const value = oldCall(a, b);", control.LineCompareLeftText);
            Assert.Equal("const value = newCall(a, c);", control.LineCompareRightText);

            control.SelectDiffRowForLineCompare(null);
            Assert.False(control.IsLineComparePanelVisible);
        });
    }

    [Fact]
    public void MultiFileCompareControl_ToggleWrapAndSelectRow_UpdatesLineComparePanel()
    {
        RunOnStaThread(() =>
        {
            EnsureWpfResourcesLoaded();
            var control = new MultiFileCompareControl();

            Assert.Equal(TextWrapping.NoWrap, control.DiffTextWrapping);
            Assert.Equal(TextTrimming.CharacterEllipsis, control.DiffTextTrimming);
            Assert.False(control.IsLineComparePanelVisible);

            Assert.True(control.ToggleLineWrap());
            Assert.Equal(TextWrapping.Wrap, control.DiffTextWrapping);
            Assert.Equal(TextTrimming.None, control.DiffTextTrimming);

            var row = new TinyFileViewer.Domain.MultiDiffRow(
                BaselineLineNumber: 10,
                BaselineText: "base line",
                Cells:
                [
                    new TinyFileViewer.Domain.MultiDiffCell(10, "base line", TinyFileViewer.Domain.DiffLineKind.Unchanged),
                    new TinyFileViewer.Domain.MultiDiffCell(10, "modified line", TinyFileViewer.Domain.DiffLineKind.Modified),
                    new TinyFileViewer.Domain.MultiDiffCell(10, "base line", TinyFileViewer.Domain.DiffLineKind.Unchanged)
                ],
                HasAnyDiff: true,
                HunkIndex: 0);

            control.SelectMultiRowForLineCompare(row, ["C:\\a\\base.txt", "C:\\b\\v2.txt", "C:\\c\\v3.txt"]);

            Assert.True(control.IsLineComparePanelVisible);
            Assert.Equal(3, control.MultiLineCompareRows.Count);
            Assert.Equal("base line", control.MultiLineCompareRows[0].Text);
            Assert.Equal("modified line", control.MultiLineCompareRows[1].Text);
            Assert.Equal("base line", control.MultiLineCompareRows[2].Text);

            control.SelectMultiRowForLineCompare(null);
            Assert.False(control.IsLineComparePanelVisible);
        });
    }

    private static void EnsureWpfResourcesLoaded()
    {
        System.Windows.Application.ResourceAssembly ??= typeof(FileCompareControl).Assembly;
        if (System.Windows.Application.Current is null)
        {
            try
            {
                _ = new System.Windows.Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            }
            catch (InvalidOperationException)
            {
                // Another test class created the AppDomain's Application instance concurrently.
            }
        }

        var app = System.Windows.Application.Current;
        if (app is null) return;

        var resources = app.Resources;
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
