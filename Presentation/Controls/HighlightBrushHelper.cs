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

    public static Color? TryParseHexColor(string? hex)
    {
        string? normalized = PinnedFileHighlightPalette.NormalizeHex(hex);
        if (normalized is null) return null;

        try
        {
            return (Color)ColorConverter.ConvertFromString(normalized);
        }
        catch
        {
            return null;
        }
    }

    public static void ApplyRowHighlightBorder(Border border, Color? highlightColor, bool isActive = false)
    {
        if (highlightColor.HasValue)
        {
            Color c = highlightColor.Value;
            byte bgAlpha = isActive ? (byte)76 : (byte)46;
            byte borderAlpha = isActive ? (byte)255 : (byte)215;
            border.Background = new SolidColorBrush(Color.FromArgb(bgAlpha, c.R, c.G, c.B));
            border.BorderBrush = new SolidColorBrush(Color.FromArgb(borderAlpha, c.R, c.G, c.B));
            border.BorderThickness = isActive ? new Thickness(4, 1.5, 1.5, 1.5) : new Thickness(4, 1, 1, 1);
        }
        else
        {
            border.SetResourceReference(Border.BackgroundProperty, isActive ? "BgSelectedBrush" : "BgElevatedBrush");
            border.SetResourceReference(Border.BorderBrushProperty, isActive ? "AccentBrush" : "BorderSubtleBrush");
            border.BorderThickness = new Thickness(1);
        }
    }

    public static void ApplyTabHighlightBorder(Border border, Color? highlightColor, bool isActive = false)
    {
        if (highlightColor.HasValue)
        {
            Color c = highlightColor.Value;
            if (isActive)
            {
                border.Background = new SolidColorBrush(Color.FromArgb(72, c.R, c.G, c.B));
                border.BorderBrush = new SolidColorBrush(Color.FromArgb(255, c.R, c.G, c.B));
                border.BorderThickness = new Thickness(1.5, 1.5, 1.5, 2.5);
            }
            else
            {
                border.SetResourceReference(Border.BackgroundProperty, "BgElevatedBrush");
                border.BorderBrush = new SolidColorBrush(Color.FromArgb(220, c.R, c.G, c.B));
                border.BorderThickness = new Thickness(0, 0, 0, 2.5);
            }
        }
        else
        {
            border.SetResourceReference(Border.BackgroundProperty, isActive ? "BgSelectedBrush" : "BgElevatedBrush");
            border.SetResourceReference(Border.BorderBrushProperty, isActive ? "AccentBrush" : "BorderSubtleBrush");
            border.BorderThickness = isActive ? new Thickness(1.5) : new Thickness(1);
        }
    }
}
