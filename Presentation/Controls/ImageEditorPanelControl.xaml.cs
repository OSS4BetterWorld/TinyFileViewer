using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Controls;

public sealed record ImageOperationRequest(string OperationId, ImageOperationOptions Options, string Label);

public partial class ImageEditorPanelControl : UserControl
{
    private readonly DispatcherTimer _previewTimer;
    private ImageOperationRequest? _pendingPreview;
    private bool _suppressEvents;
    private int _currentWidth = 1;
    private int _currentHeight = 1;
    private ImageRegion _activeSelection;
    private int _pickedSeedX = -1;
    private int _pickedSeedY = -1;

    public bool IsEyedropperActive => btn_rmbg_eyedropper.IsChecked == true;

    public event EventHandler<ImageOperationRequest>? OperationApplyRequested;
    public event EventHandler<ImageOperationRequest>? OperationPreviewRequested;
    public event EventHandler? PreviewCancelled;
    public event EventHandler<bool>? CompareOriginalChanged;
    public event EventHandler<bool>? EyedropperModeChanged;
    public event EventHandler? UndoRequested;
    public event EventHandler? RedoRequested;
    public event EventHandler? ResetRequested;
    public event EventHandler? SaveRequested;
    public event EventHandler? SaveAsRequested;

    public ImageEditorPanelControl()
    {
        _previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };
        _previewTimer.Tick += (_, _) =>
        {
            _previewTimer.Stop();
            if (_pendingPreview is not null)
            {
                btn_img_cancel_preview.IsEnabled = true;
                OperationPreviewRequested?.Invoke(this, _pendingPreview);
            }
        };
        InitializeComponent();
    }

    public void UpdateImageState(int width, int height, bool canUndo, bool canRedo, int editCount, bool isDirty)
    {
        _currentWidth = Math.Max(1, width);
        _currentHeight = Math.Max(1, height);

        btn_img_undo.IsEnabled = canUndo;
        btn_img_redo.IsEnabled = canRedo;
        string dirtyMark = isDirty ? "● " : string.Empty;
        lbl_img_edit_info.Text = $"{dirtyMark}{width} × {height} px | {editCount} edit(s)";

        _suppressEvents = true;
        txt_resize_w.Text = width.ToString();
        txt_resize_h.Text = height.ToString();
        if (_activeSelection.IsEmpty)
        {
            txt_crop_x.Text = "0";
            txt_crop_y.Text = "0";
            txt_crop_w.Text = width.ToString();
            txt_crop_h.Text = height.ToString();
        }
        _suppressEvents = false;
    }

    public void UpdateSelection(ImageRegion region)
    {
        _activeSelection = region;
        bool hasRegion = !region.IsEmpty;
        chk_filter_region_only.IsEnabled = hasRegion;
        if (!hasRegion)
        {
            chk_filter_region_only.IsChecked = false;
        }

        _suppressEvents = true;
        if (hasRegion)
        {
            txt_crop_x.Text = region.X.ToString();
            txt_crop_y.Text = region.Y.ToString();
            txt_crop_w.Text = region.Width.ToString();
            txt_crop_h.Text = region.Height.ToString();
        }
        else
        {
            txt_crop_x.Text = "0";
            txt_crop_y.Text = "0";
            txt_crop_w.Text = _currentWidth.ToString();
            txt_crop_h.Text = _currentHeight.ToString();
        }
        _suppressEvents = false;
    }

    public void SetPickedColor(int seedX, int seedY, ImageColor color)
    {
        _pickedSeedX = seedX;
        _pickedSeedY = seedY;
        _suppressEvents = true;
        txt_rmbg_hex.Text = color.ToHex();
        swatch_rmbg_color.Background = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
        btn_rmbg_eyedropper.IsChecked = false;
        _suppressEvents = false;
        EyedropperModeChanged?.Invoke(this, false);
        SchedulePreview(BuildRemoveBgRequest());
    }

    public void ClearPreviewState()
    {
        _previewTimer.Stop();
        _pendingPreview = null;
        btn_img_cancel_preview.IsEnabled = false;
    }

    public void ResetSlidersToNeutral()
    {
        _suppressEvents = true;
        sld_rot_angle.Value = 0;
        lbl_rot_angle.Text = "0°";
        sld_brightness.Value = 0;
        lbl_tone_brightness.Text = "0";
        sld_contrast.Value = 0;
        lbl_tone_contrast.Text = "0";
        sld_saturation.Value = 0;
        lbl_tone_saturation.Text = "0";
        sld_hue.Value = 0;
        lbl_tone_hue.Text = "0°";
        sld_temp.Value = 0;
        lbl_tone_temp.Text = "0";
        sld_gamma.Value = 1.0;
        lbl_tone_gamma.Text = "1.00";
        _suppressEvents = false;
        ClearPreviewState();
    }

    private void SchedulePreview(ImageOperationRequest request)
    {
        _pendingPreview = request;
        _previewTimer.Stop();
        _previewTimer.Start();
    }

    private void CommitOperation(ImageOperationRequest request)
    {
        ClearPreviewState();
        OperationApplyRequested?.Invoke(this, request);
    }

    // Top bar handlers
    private void OnSaveClick(object sender, RoutedEventArgs e) => SaveRequested?.Invoke(this, EventArgs.Empty);
    private void OnSaveAsClick(object sender, RoutedEventArgs e) => SaveAsRequested?.Invoke(this, EventArgs.Empty);
    private void OnUndoClick(object sender, RoutedEventArgs e) => UndoRequested?.Invoke(this, EventArgs.Empty);
    private void OnRedoClick(object sender, RoutedEventArgs e) => RedoRequested?.Invoke(this, EventArgs.Empty);
    private void OnResetClick(object sender, RoutedEventArgs e) => ResetRequested?.Invoke(this, EventArgs.Empty);

    private void OnCompareMouseDown(object sender, MouseButtonEventArgs e) => CompareOriginalChanged?.Invoke(this, true);
    private void OnCompareMouseUp(object sender, MouseButtonEventArgs e) => CompareOriginalChanged?.Invoke(this, false);
    private void OnCompareMouseLeave(object sender, MouseEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) CompareOriginalChanged?.Invoke(this, false);
    }

    private void OnCancelPreviewClick(object sender, RoutedEventArgs e)
    {
        ResetSlidersToNeutral();
        PreviewCancelled?.Invoke(this, EventArgs.Empty);
    }

    // Category tabs
    private void OnCategoryClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button clicked) return;

        panel_cat_geometry.Visibility = clicked == btn_cat_geometry ? Visibility.Visible : Visibility.Collapsed;
        panel_cat_background.Visibility = clicked == btn_cat_background ? Visibility.Visible : Visibility.Collapsed;
        panel_cat_tone.Visibility = clicked == btn_cat_tone ? Visibility.Visible : Visibility.Collapsed;
        panel_cat_effects.Visibility = clicked == btn_cat_effects ? Visibility.Visible : Visibility.Collapsed;
        panel_cat_filters.Visibility = clicked == btn_cat_filters ? Visibility.Visible : Visibility.Collapsed;

        Button[] tabs = [btn_cat_geometry, btn_cat_background, btn_cat_tone, btn_cat_effects, btn_cat_filters];
        foreach (var btn in tabs)
        {
            btn.Style = (Style)FindResource(btn == clicked ? "sc_btn_primary" : "sc_btn");
        }
    }

    // --- GEOMETRY (1-5) ---
    private void OnApplyCropClick(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(txt_crop_x.Text, out int x) ||
            !int.TryParse(txt_crop_y.Text, out int y) ||
            !int.TryParse(txt_crop_w.Text, out int w) ||
            !int.TryParse(txt_crop_h.Text, out int h) ||
            w <= 0 || h <= 0)
        {
            return;
        }

        CommitOperation(new ImageOperationRequest(
            "crop",
            new ImageOperationOptions { Region = new ImageRegion(x, y, w, h) },
            $"Crop ({w}×{h})"));
    }

    private void OnResizeWidthChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressEvents || chk_resize_aspect.IsChecked != true) return;
        if (int.TryParse(txt_resize_w.Text, out int newW) && newW > 0)
        {
            int newH = Math.Max(1, (int)Math.Round(newW * (_currentHeight / (double)_currentWidth)));
            _suppressEvents = true;
            txt_resize_h.Text = newH.ToString();
            _suppressEvents = false;
        }
    }

    private void OnResizeHeightChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressEvents || chk_resize_aspect.IsChecked != true) return;
        if (int.TryParse(txt_resize_h.Text, out int newH) && newH > 0)
        {
            int newW = Math.Max(1, (int)Math.Round(newH * (_currentWidth / (double)_currentHeight)));
            _suppressEvents = true;
            txt_resize_w.Text = newW.ToString();
            _suppressEvents = false;
        }
    }

    private void OnResizePercentClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Content is not string label) return;
        string digits = label.Replace("%", "");
        if (!double.TryParse(digits, out double pct)) return;

        int newW = Math.Max(1, (int)Math.Round(_currentWidth * pct / 100.0));
        int newH = Math.Max(1, (int)Math.Round(_currentHeight * pct / 100.0));
        _suppressEvents = true;
        txt_resize_w.Text = newW.ToString();
        txt_resize_h.Text = newH.ToString();
        _suppressEvents = false;
    }

    private void OnApplyResizeClick(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(txt_resize_w.Text, out int w) || !int.TryParse(txt_resize_h.Text, out int h) || w <= 0 || h <= 0)
        {
            return;
        }

        CommitOperation(new ImageOperationRequest(
            "resize",
            new ImageOperationOptions { TargetWidth = w, TargetHeight = h },
            $"Resize ({w}×{h})"));
    }

    private void OnRotateCcwClick(object sender, RoutedEventArgs e) =>
        CommitOperation(new ImageOperationRequest("rotate_90", new ImageOperationOptions { Degrees = -90 }, "Rotate 90° CCW"));

    private void OnRotateCwClick(object sender, RoutedEventArgs e) =>
        CommitOperation(new ImageOperationRequest("rotate_90", new ImageOperationOptions { Degrees = 90 }, "Rotate 90° CW"));

    private void OnRotate180Click(object sender, RoutedEventArgs e) =>
        CommitOperation(new ImageOperationRequest("rotate_90", new ImageOperationOptions { Degrees = 180 }, "Rotate 180°"));

    private void OnRotateAngleSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressEvents || lbl_rot_angle is null) return;
        double deg = Math.Round(e.NewValue, 1);
        lbl_rot_angle.Text = $"{deg:F1}°";
        if (IsLoaded) SchedulePreview(new ImageOperationRequest("rotate_free", new ImageOperationOptions { Degrees = deg }, $"Rotate {deg:F1}°"));
    }

    private void OnApplyRotateFreeClick(object sender, RoutedEventArgs e)
    {
        double deg = Math.Round(sld_rot_angle.Value, 1);
        if (Math.Abs(deg) < 0.05) return;
        CommitOperation(new ImageOperationRequest("rotate_free", new ImageOperationOptions { Degrees = deg }, $"Rotate {deg:F1}°"));
        ResetSlidersToNeutral();
    }

    private void OnFlipHClick(object sender, RoutedEventArgs e) =>
        CommitOperation(new ImageOperationRequest("flip", new ImageOperationOptions { FlipHorizontal = true }, "Flip Horizontal"));

    private void OnFlipVClick(object sender, RoutedEventArgs e) =>
        CommitOperation(new ImageOperationRequest("flip", new ImageOperationOptions { FlipHorizontal = false }, "Flip Vertical"));

    // --- BACKGROUND & CANVAS (6-8) ---
    private void OnEyedropperToggled(object sender, RoutedEventArgs e)
    {
        if (_suppressEvents) return;
        EyedropperModeChanged?.Invoke(this, btn_rmbg_eyedropper.IsChecked == true);
    }

    private void OnRemoveBgHexChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressEvents || swatch_rmbg_color is null) return;
        if (ImageColor.TryParseHex(txt_rmbg_hex.Text, out var parsed))
        {
            swatch_rmbg_color.Background = new SolidColorBrush(Color.FromRgb(parsed.R, parsed.G, parsed.B));
        }
    }

    private void OnRemoveBgParamChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents || !IsLoaded) return;
        SchedulePreview(BuildRemoveBgRequest());
    }

    private void OnRemoveBgSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressEvents || lbl_rmbg_tol is null || lbl_rmbg_feather is null) return;
        lbl_rmbg_tol.Text = $"{sld_rmbg_tol.Value:F0}";
        lbl_rmbg_feather.Text = $"{sld_rmbg_feather.Value:F0} px";
        if (IsLoaded) SchedulePreview(BuildRemoveBgRequest());
    }

    private ImageOperationRequest BuildRemoveBgRequest()
    {
        bool floodFill = cmb_rmbg_mode.SelectedIndex == 0;
        string? hex = string.IsNullOrWhiteSpace(txt_rmbg_hex.Text) ? null : txt_rmbg_hex.Text.Trim();
        return new ImageOperationRequest(
            "remove_bg",
            new ImageOperationOptions
            {
                UseFloodFill = floodFill,
                Tolerance = sld_rmbg_tol.Value,
                Feather = (int)Math.Round(sld_rmbg_feather.Value),
                ColorHex = hex,
                SeedX = _pickedSeedX,
                SeedY = _pickedSeedY
            },
            "Remove Background");
    }

    private void OnPreviewRemoveBgClick(object sender, RoutedEventArgs e) => SchedulePreview(BuildRemoveBgRequest());
    private void OnApplyRemoveBgClick(object sender, RoutedEventArgs e) => CommitOperation(BuildRemoveBgRequest());

    private void OnFillSwatchClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string hex)
        {
            txt_fill_hex.Text = hex;
        }
    }

    private void OnApplyFillBgClick(object sender, RoutedEventArgs e)
    {
        string hex = string.IsNullOrWhiteSpace(txt_fill_hex.Text) ? "#FFFFFF" : txt_fill_hex.Text.Trim();
        CommitOperation(new ImageOperationRequest("fill_bg", new ImageOperationOptions { ColorHex = hex }, $"Fill Background ({hex})"));
    }

    private void OnBorderSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (lbl_border_px is not null) lbl_border_px.Text = $"{e.NewValue:F0} px";
    }

    private void OnApplyAddBorderClick(object sender, RoutedEventArgs e)
    {
        int px = (int)Math.Round(sld_border_px.Value);
        string hex = string.IsNullOrWhiteSpace(txt_border_hex.Text) ? "#FFFFFF" : txt_border_hex.Text.Trim();
        CommitOperation(new ImageOperationRequest("add_border", new ImageOperationOptions { BorderThickness = px, ColorHex = hex }, $"Add Border ({px}px)"));
    }

    // --- TONE & COLOR (9-15) ---
    private void OnBrightnessSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressEvents || lbl_tone_brightness is null) return;
        double v = Math.Round(e.NewValue);
        lbl_tone_brightness.Text = v > 0 ? $"+{v:F0}" : $"{v:F0}";
        if (IsLoaded) SchedulePreview(new ImageOperationRequest("brightness", new ImageOperationOptions { Amount = v }, $"Brightness ({lbl_tone_brightness.Text})"));
    }

    private void OnApplyBrightnessClick(object sender, RoutedEventArgs e)
    {
        double v = Math.Round(sld_brightness.Value);
        if (Math.Abs(v) < 0.5) return;
        CommitOperation(new ImageOperationRequest("brightness", new ImageOperationOptions { Amount = v }, $"Brightness ({v:+0;-0})"));
        ResetSlidersToNeutral();
    }

    private void OnContrastSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressEvents || lbl_tone_contrast is null) return;
        double v = Math.Round(e.NewValue);
        lbl_tone_contrast.Text = v > 0 ? $"+{v:F0}" : $"{v:F0}";
        if (IsLoaded) SchedulePreview(new ImageOperationRequest("contrast", new ImageOperationOptions { Amount = v }, $"Contrast ({lbl_tone_contrast.Text})"));
    }

    private void OnApplyContrastClick(object sender, RoutedEventArgs e)
    {
        double v = Math.Round(sld_contrast.Value);
        if (Math.Abs(v) < 0.5) return;
        CommitOperation(new ImageOperationRequest("contrast", new ImageOperationOptions { Amount = v }, $"Contrast ({v:+0;-0})"));
        ResetSlidersToNeutral();
    }

    private void OnSaturationSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressEvents || lbl_tone_saturation is null) return;
        double v = Math.Round(e.NewValue);
        lbl_tone_saturation.Text = v > 0 ? $"+{v:F0}" : $"{v:F0}";
        if (IsLoaded) SchedulePreview(new ImageOperationRequest("saturation", new ImageOperationOptions { Amount = v }, $"Saturation ({lbl_tone_saturation.Text})"));
    }

    private void OnApplySaturationClick(object sender, RoutedEventArgs e)
    {
        double v = Math.Round(sld_saturation.Value);
        if (Math.Abs(v) < 0.5) return;
        CommitOperation(new ImageOperationRequest("saturation", new ImageOperationOptions { Amount = v }, $"Saturation ({v:+0;-0})"));
        ResetSlidersToNeutral();
    }

    private void OnHueSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressEvents || lbl_tone_hue is null) return;
        double v = Math.Round(e.NewValue);
        lbl_tone_hue.Text = $"{v:F0}°";
        if (IsLoaded) SchedulePreview(new ImageOperationRequest("hue_shift", new ImageOperationOptions { Amount = v }, $"Hue ({v:F0}°)"));
    }

    private void OnApplyHueClick(object sender, RoutedEventArgs e)
    {
        double v = Math.Round(sld_hue.Value);
        if (Math.Abs(v) < 0.5) return;
        CommitOperation(new ImageOperationRequest("hue_shift", new ImageOperationOptions { Amount = v }, $"Hue ({v:F0}°)"));
        ResetSlidersToNeutral();
    }

    private void OnTempSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressEvents || lbl_tone_temp is null) return;
        double v = Math.Round(e.NewValue);
        lbl_tone_temp.Text = v > 0 ? $"+{v:F0}" : $"{v:F0}";
        if (IsLoaded) SchedulePreview(new ImageOperationRequest("temperature", new ImageOperationOptions { Amount = v }, $"Temperature ({lbl_tone_temp.Text})"));
    }

    private void OnApplyTempClick(object sender, RoutedEventArgs e)
    {
        double v = Math.Round(sld_temp.Value);
        if (Math.Abs(v) < 0.5) return;
        CommitOperation(new ImageOperationRequest("temperature", new ImageOperationOptions { Amount = v }, $"Temperature ({v:+0;-0})"));
        ResetSlidersToNeutral();
    }

    private void OnGammaSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressEvents || lbl_tone_gamma is null) return;
        double v = Math.Round(e.NewValue, 2);
        lbl_tone_gamma.Text = $"{v:F2}";
        if (IsLoaded) SchedulePreview(new ImageOperationRequest("gamma", new ImageOperationOptions { Amount = v }, $"Gamma ({v:F2})"));
    }

    private void OnApplyGammaClick(object sender, RoutedEventArgs e)
    {
        double v = Math.Round(sld_gamma.Value, 2);
        if (Math.Abs(v - 1.0) < 0.01) return;
        CommitOperation(new ImageOperationRequest("gamma", new ImageOperationOptions { Amount = v }, $"Gamma ({v:F2})"));
        ResetSlidersToNeutral();
    }

    private void OnApplyAutoEnhanceClick(object sender, RoutedEventArgs e) =>
        CommitOperation(new ImageOperationRequest("auto_enhance", ImageOperationOptions.Default, "Auto Enhance"));

    // --- COLOR EFFECTS (16-18) ---
    private void OnApplyGrayscaleClick(object sender, RoutedEventArgs e) =>
        CommitOperation(new ImageOperationRequest("grayscale", ImageOperationOptions.Default, "Grayscale"));

    private void OnSepiaSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressEvents || lbl_effect_sepia is null) return;
        double v = Math.Round(e.NewValue);
        lbl_effect_sepia.Text = $"{v:F0}%";
        if (IsLoaded) SchedulePreview(new ImageOperationRequest("sepia", new ImageOperationOptions { Amount = v }, $"Sepia ({v:F0}%)"));
    }

    private void OnApplySepiaClick(object sender, RoutedEventArgs e)
    {
        double v = Math.Round(sld_sepia.Value);
        CommitOperation(new ImageOperationRequest("sepia", new ImageOperationOptions { Amount = v }, $"Sepia ({v:F0}%)"));
    }

    private void OnApplyInvertClick(object sender, RoutedEventArgs e) =>
        CommitOperation(new ImageOperationRequest("invert", ImageOperationOptions.Default, "Invert Colors"));

    // --- FILTERS & RETOUCH (19-20) ---
    private ImageRegion? GetOptionalFilterRegion() =>
        chk_filter_region_only.IsChecked == true && !_activeSelection.IsEmpty ? _activeSelection : null;

    private void OnBlurSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressEvents || lbl_filter_blur is null) return;
        int r = (int)Math.Round(e.NewValue);
        lbl_filter_blur.Text = $"{r} px";
        if (IsLoaded)
        {
            SchedulePreview(new ImageOperationRequest("gaussian_blur", new ImageOperationOptions { Radius = r, Region = GetOptionalFilterRegion() }, $"Blur ({r}px)"));
        }
    }

    private void OnApplyBlurClick(object sender, RoutedEventArgs e)
    {
        int r = (int)Math.Round(sld_blur_radius.Value);
        CommitOperation(new ImageOperationRequest("gaussian_blur", new ImageOperationOptions { Radius = r, Region = GetOptionalFilterRegion() }, $"Gaussian Blur ({r}px)"));
    }

    private void OnSharpenSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressEvents || lbl_filter_sharpen is null) return;
        double amt = Math.Round(e.NewValue);
        lbl_filter_sharpen.Text = $"{amt:F0}%";
        if (IsLoaded)
        {
            SchedulePreview(new ImageOperationRequest("sharpen", new ImageOperationOptions { Amount = amt, Region = GetOptionalFilterRegion() }, $"Sharpen ({amt:F0}%)"));
        }
    }

    private void OnApplySharpenClick(object sender, RoutedEventArgs e)
    {
        double amt = Math.Round(sld_sharpen_amount.Value);
        CommitOperation(new ImageOperationRequest("sharpen", new ImageOperationOptions { Amount = amt, Region = GetOptionalFilterRegion() }, $"Sharpen ({amt:F0}%)"));
    }
}
