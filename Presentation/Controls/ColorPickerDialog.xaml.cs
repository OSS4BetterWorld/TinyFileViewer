using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Controls;

public partial class ColorPickerDialog : Window
{
    private bool _isUpdating;
    private Color _currentColor;

    public string? SelectedHex { get; private set; }

    public ColorPickerDialog(string? initialHex = null)
    {
        InitializeComponent();

        _currentColor = HighlightBrushHelper.TryParseHexColor(initialHex)
                        ?? HighlightBrushHelper.TryParseHexColor(HighlightBrushHelper.DefaultColorHex)
                        ?? Color.FromRgb(0xF5, 0x9E, 0x0B);

        BuildPresetSwatches();
        ApplyColorToUi(_currentColor, updateHexBox: true);
    }

    private void BuildPresetSwatches()
    {
        wp_color_presets.Children.Clear();
        foreach (HighlightColorPreset preset in PinnedFileHighlightPalette.Presets)
        {
            Color color = HighlightBrushHelper.TryParseHexColor(preset.Hex) ?? Colors.Transparent;
            var btn = new Button
            {
                Style = (Style)FindResource("sc_color_swatch"),
                Tag = "sc_color_swatch",
                Background = new SolidColorBrush(color),
                ToolTip = $"{preset.Name} ({preset.Hex})",
                Margin = new Thickness(0, 0, 6, 6)
            };
            btn.Click += (_, _) =>
            {
                _currentColor = color;
                ApplyColorToUi(_currentColor, updateHexBox: true);
            };
            wp_color_presets.Children.Add(btn);
        }
    }

    private void ApplyColorToUi(Color color, bool updateHexBox)
    {
        _isUpdating = true;
        try
        {
            slider_color_r.Value = color.R;
            slider_color_g.Value = color.G;
            slider_color_b.Value = color.B;
            lbl_color_r.Text = color.R.ToString();
            lbl_color_g.Text = color.G.ToString();
            lbl_color_b.Text = color.B.ToString();

            var brush = new SolidColorBrush(color);
            brush.Freeze();
            border_color_preview.Background = brush;

            if (updateHexBox)
            {
                txt_color_hex.Text = FormatHex(color);
                lbl_color_validation.Visibility = Visibility.Collapsed;
            }
        }
        finally
        {
            _isUpdating = false;
        }
    }

    private void OnRgbSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isUpdating) return;

        _currentColor = Color.FromRgb(
            (byte)Math.Round(slider_color_r.Value),
            (byte)Math.Round(slider_color_g.Value),
            (byte)Math.Round(slider_color_b.Value));
        ApplyColorToUi(_currentColor, updateHexBox: true);
    }

    private void OnHexTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isUpdating) return;

        string? normalized = PinnedFileHighlightPalette.NormalizeHex(txt_color_hex.Text);
        if (normalized is null)
        {
            lbl_color_validation.Visibility = Visibility.Visible;
            return;
        }

        Color? parsed = HighlightBrushHelper.TryParseHexColor(normalized);
        if (parsed.HasValue)
        {
            lbl_color_validation.Visibility = Visibility.Collapsed;
            _currentColor = parsed.Value;
            ApplyColorToUi(_currentColor, updateHexBox: false);
        }
    }

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        string? normalized = PinnedFileHighlightPalette.NormalizeHex(txt_color_hex.Text) ?? FormatHex(_currentColor);
        SelectedHex = normalized;
        DialogResult = true;
    }

    private static string FormatHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
}
