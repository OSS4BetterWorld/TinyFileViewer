using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Controls;

/// <summary>
/// Shared helper for multi-color highlight brush creation and color selector ComboBox setup.
/// </summary>
internal static class HighlightBrushHelper
{
    public const string DefaultColorHex = "#F59E0B";

    public static Brush? CreateHighlightBrush(string? colorHex, FrameworkElement resourceOwner)
    {
        string? normalized = PinnedFileHighlightPalette.NormalizeHex(colorHex);
        if (normalized is not null)
        {
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(normalized);
                // Use translucent alpha so text remains readable in both Dark and Light themes.
                var translucent = Color.FromArgb(80, color.R, color.G, color.B);
                var brush = new SolidColorBrush(translucent);
                brush.Freeze();
                return brush;
            }
            catch
            {
                // Fall back to theme brush below.
            }
        }

        return resourceOwner.TryFindResource("HighlightBgBrush") as Brush;
    }

    public static void PopulateColorSelector(ComboBox comboBox)
    {
        comboBox.ItemsSource = PinnedFileHighlightPalette.Presets;
        comboBox.SelectedIndex = 0;
    }

    public static string GetSelectedColorHex(ComboBox comboBox)
    {
        if (comboBox.SelectedItem is HighlightColorPreset preset)
        {
            return preset.Hex;
        }
        return DefaultColorHex;
    }
}
