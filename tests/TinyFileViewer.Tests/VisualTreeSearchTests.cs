using System.Windows.Controls;
using System.Windows.Documents;
using TinyFileViewer.Presentation;

namespace TinyFileViewer.Tests;

public class VisualTreeSearchTests
{
    [Fact]
    public void FindVisualParent_FromRunInsideTextBlock_ReturnsListBoxItem()
    {
        RunOnStaThread(() =>
        {
            var run = new Run("hello");
            var textBlock = new TextBlock();
            textBlock.Inlines.Add(run);

            var border = new Border { Child = textBlock };
            var item = new ListBoxItem { Content = border };

            // Force visual tree construction so VisualTreeHelper.GetParent connects Border -> ContentPresenter -> ListBoxItem.
            var listBox = new ListBox();
            listBox.Items.Add(item);
            listBox.Measure(new System.Windows.Size(200, 100));
            listBox.Arrange(new System.Windows.Rect(0, 0, 200, 100));
            item.ApplyTemplate();
            item.UpdateLayout();

            var found = VisualTreeSearch.FindVisualParent<ListBoxItem>(run);

            Assert.Same(item, found);
        });
    }

    [Fact]
    public void FindVisualParent_FromNestedSpanRun_ReturnsTextBlock()
    {
        RunOnStaThread(() =>
        {
            var run = new Run("nested");
            var span = new Span(run);
            var textBlock = new TextBlock();
            textBlock.Inlines.Add(span);

            var found = VisualTreeSearch.FindVisualParent<TextBlock>(run);
            var missing = VisualTreeSearch.FindVisualParent<Button>(run);

            Assert.Same(textBlock, found);
            Assert.Null(missing);
        });
    }

    [Fact]
    public void FindVisualParent_NullInput_ReturnsNull()
    {
        Assert.Null(VisualTreeSearch.FindVisualParent<ListBoxItem>(null));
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
}
