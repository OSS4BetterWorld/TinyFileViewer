using System.Windows;
using System.Windows.Controls;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Controls;

internal static class ChecklistLayoutBuilder
{
    public static readonly int[] SupportedColumnCounts = [2, 3, 4, 5, 6];

    public static void PopulateItems(
        Grid host,
        IReadOnlyList<UIElement> itemElements,
        ChecklistViewMode viewMode,
        int columnCount)
    {
        host.Children.Clear();
        host.ColumnDefinitions.Clear();
        host.RowDefinitions.Clear();

        if (itemElements.Count == 0)
        {
            return;
        }

        if (viewMode != ChecklistViewMode.Columns)
        {
            var stack = new StackPanel();
            foreach (var element in itemElements)
            {
                stack.Children.Add(element);
            }
            host.Children.Add(stack);
            return;
        }

        int cols = ChecklistService.ClampColumnCount(columnCount);
        var columnPanels = new StackPanel[cols];
        for (int c = 0; c < cols; c++)
        {
            host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var colPanel = new StackPanel
            {
                Margin = new Thickness(0, 0, c < cols - 1 ? 6 : 0, 0)
            };
            Grid.SetColumn(colPanel, c);
            host.Children.Add(colPanel);
            columnPanels[c] = colPanel;
        }

        for (int i = 0; i < itemElements.Count; i++)
        {
            columnPanels[i % cols].Children.Add(itemElements[i]);
        }
    }
}
