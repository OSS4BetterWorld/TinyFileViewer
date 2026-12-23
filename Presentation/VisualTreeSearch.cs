using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace TinyFileViewer.Presentation;

/// <summary>
/// Provides safe visual and content tree traversal helpers for WPF elements.
/// </summary>
public static class VisualTreeSearch
{
    /// <summary>
    /// Walks up the visual or content/logical tree from <paramref name="child"/> to find the first ancestor of type <typeparamref name="T"/>.
    /// </summary>
    public static T? FindVisualParent<T>(DependencyObject? child) where T : DependencyObject
    {
        DependencyObject? current = child;
        while (current is not null)
        {
            if (current is T match) return match;
            current = GetParent(current);
        }
        return null;
    }

    /// <summary>
    /// Recursively searches the visual tree under <paramref name="parent"/> for the first descendant of type <typeparamref name="T"/>.
    /// </summary>
    public static T? FindVisualChild<T>(DependencyObject? parent) where T : DependencyObject
    {
        if (parent is not (Visual or Visual3D)) return null;

        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match) return match;
            var nested = FindVisualChild<T>(child);
            if (nested is not null) return nested;
        }
        return null;
    }

    private static DependencyObject? GetParent(DependencyObject current)
    {
        // VisualTreeHelper.GetParent throws InvalidOperationException for non-Visuals such as Run/Span.
        if (current is Visual or Visual3D)
        {
            return VisualTreeHelper.GetParent(current);
        }

        if (current is ContentElement contentElement)
        {
            var contentParent = ContentOperations.GetParent(contentElement);
            if (contentParent is not null)
            {
                return contentParent;
            }
        }

        return LogicalTreeHelper.GetParent(current);
    }
}
