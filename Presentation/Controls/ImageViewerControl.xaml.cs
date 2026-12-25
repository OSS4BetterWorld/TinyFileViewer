using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.ImageProcessing;
using TinyFileViewer.Infrastructure.Services;

namespace TinyFileViewer.Presentation.Controls;

public partial class ImageViewerControl : UserControl, IEditableDocumentControl
{
    private BitmapSource? _bitmap;
    private WpfClipboardService? _clipboard;
    private IImageOperationRegistry _operationRegistry = new ImageOperationRegistry();
    private IImageCodecService _codecService = new WpfImageCodecService();
    private ImageCacheService? _imageCache;
    private string _filePath = string.Empty;

    private readonly ImageEditHistory _history = new(maxEntries: 25);
    private bool _isEditMode;
    private bool _isBusy;
    private bool _hasUnsavedChanges;
    private int _previewGeneration;

    private double _zoom = 1.0;
    private bool _isDraggingSelection;
    private bool _isPanning;
    private Point _dragStart;
    private Point _panStartScreen;
    private double _panStartHOffset;
    private double _panStartVOffset;
    private ImageRegion _currentRegion;

    public bool ClickToCopyEnabled { get; set; }
    public bool IsEditMode => _isEditMode;
    public bool HasUnsavedChanges => _hasUnsavedChanges;

    public event EventHandler<string>? StatusChanged;
    public event EventHandler<bool>? DirtyStateChanged;
    public event EventHandler<bool>? EditModeChanged;
    public event EventHandler<string>? FileSaved;

    public ImageViewerControl()
    {
        InitializeComponent();
        WireEditorPanelEvents();
    }

    private void WireEditorPanelEvents()
    {
        ctrl_image_editor.OperationApplyRequested += async (_, req) => await ApplyOperationAsync(req);
        ctrl_image_editor.OperationPreviewRequested += async (_, req) => await PreviewOperationAsync(req);
        ctrl_image_editor.PreviewCancelled += (_, _) => RestoreCommittedBitmap();
        ctrl_image_editor.CompareOriginalChanged += (_, showOriginal) =>
        {
            if (!_history.IsInitialized) return;
            var target = showOriginal ? _history.Original : _history.Current;
            DisplayBuffer(target, preserveZoom: true);
            StatusChanged?.Invoke(this, showOriginal ? "Comparing: Original Image" : "Comparing: Edited Image");
        };
        ctrl_image_editor.EyedropperModeChanged += (_, active) =>
        {
            UpdateCanvasCursor();
            StatusChanged?.Invoke(this, active ? "Eyedropper ON: click image to pick background color" : "Eyedropper OFF");
        };
        ctrl_image_editor.UndoRequested += (_, _) => PerformUndo();
        ctrl_image_editor.RedoRequested += (_, _) => PerformRedo();
        ctrl_image_editor.ResetRequested += (_, _) => PerformReset();
        ctrl_image_editor.SaveRequested += async (_, _) => await SaveAsync();
        ctrl_image_editor.SaveAsRequested += async (_, _) => await SaveAsAsync();
    }

    public void RefreshTheme() { }

    public void LoadImage(
        BitmapSource bitmap,
        WpfClipboardService clipboard,
        string? filePath = null,
        IImageOperationRegistry? operationRegistry = null,
        IImageCodecService? codecService = null,
        ImageCacheService? imageCache = null)
    {
        _bitmap = bitmap;
        _clipboard = clipboard;
        _filePath = filePath ?? string.Empty;
        if (operationRegistry is not null) _operationRegistry = operationRegistry;
        if (codecService is not null) _codecService = codecService;
        _imageCache = imageCache;

        DisplayBitmap(bitmap, fitToWindow: true);
        ClearSelection();
        StatusChanged?.Invoke(this, $"Loaded image: {bitmap.PixelWidth} × {bitmap.PixelHeight} px");
    }

    public void UpdateFilePath(string newFilePath)
    {
        _filePath = newFilePath ?? string.Empty;
    }

    public async Task<bool> SetEditModeAsync(bool enabled)
    {
        if (_bitmap is null) return false;
        if (_isEditMode == enabled) return true;

        if (enabled)
        {
            if (!_history.IsInitialized)
            {
                var initialBuffer = _codecService.FromBitmapSource(_bitmap);
                _history.Initialize(initialBuffer);
            }

            _isEditMode = true;
            col_img_editor_sidebar.Width = new GridLength(310);
            ctrl_image_editor.Visibility = Visibility.Visible;
            border_img_checkerboard.Visibility = Visibility.Visible;
            SyncEditorPanelState();
            ctrl_image_editor.UpdateSelection(_currentRegion);
            UpdateCanvasCursor();

            EditModeChanged?.Invoke(this, true);
            StatusChanged?.Invoke(this, $"Image Edit Mode ON ({_bitmap.PixelWidth} × {_bitmap.PixelHeight} px) — 20 operations ready");
            return true;
        }
        else
        {
            if (!await ConfirmDiscardOrSaveAsync())
            {
                return false;
            }

            _isEditMode = false;
            col_img_editor_sidebar.Width = new GridLength(0);
            ctrl_image_editor.Visibility = Visibility.Collapsed;
            ctrl_image_editor.ResetSlidersToNeutral();
            RestoreCommittedBitmap();
            border_img_checkerboard.Visibility = _history.IsInitialized && _history.Current.HasTransparency()
                ? Visibility.Visible
                : Visibility.Collapsed;
            UpdateCanvasCursor();

            EditModeChanged?.Invoke(this, false);
            StatusChanged?.Invoke(this, $"Image View Mode ({_bitmap.PixelWidth} × {_bitmap.PixelHeight} px)");
            return true;
        }
    }

    public async Task<bool> ConfirmDiscardOrSaveAsync()
    {
        if (!_hasUnsavedChanges) return true;

        string name = string.IsNullOrEmpty(_filePath) ? "this image" : Path.GetFileName(_filePath);
        var choice = MessageBox.Show(
            Window.GetWindow(this),
            $"You have unsaved edits in '{name}'.\n\nSave changes before continuing?",
            "Unsaved Image Changes",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Question);

        if (choice == MessageBoxResult.Cancel)
        {
            return false;
        }

        if (choice == MessageBoxResult.Yes)
        {
            return await SaveAsync();
        }

        // Discard edits back to original saved snapshot
        if (_history.IsInitialized)
        {
            _history.Initialize(_history.Original);
            RestoreCommittedBitmap();
            SyncEditorPanelState();
        }
        UpdateDirtyState(false);
        return true;
    }

    public Task<bool> SaveAsync()
    {
        if (!_isEditMode || !_history.IsInitialized) return Task.FromResult(false);
        if (string.IsNullOrWhiteSpace(_filePath))
        {
            return SaveAsAsync();
        }

        return SaveBufferToPathAsync(_filePath, promptAlphaUpgrade: true);
    }

    public Task<bool> SaveAsAsync()
    {
        if (!_isEditMode || !_history.IsInitialized) return Task.FromResult(false);

        string defaultName = string.IsNullOrEmpty(_filePath)
            ? "edited.png"
            : Path.GetFileName(_filePath);
        bool hasAlpha = _history.Current.HasTransparency();
        if (hasAlpha && !_codecService.FormatSupportsAlpha(defaultName))
        {
            defaultName = Path.ChangeExtension(defaultName, ".png");
        }

        var dialog = new SaveFileDialog
        {
            Title = "Save Image As",
            InitialDirectory = string.IsNullOrEmpty(_filePath) ? Environment.CurrentDirectory : Path.GetDirectoryName(_filePath),
            FileName = defaultName,
            Filter = "PNG Image (*.png)|*.png|JPEG Image (*.jpg;*.jpeg)|*.jpg;*.jpeg|BMP Image (*.bmp)|*.bmp|TIFF Image (*.tif;*.tiff)|*.tif;*.tiff|GIF Image (*.gif)|*.gif"
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return Task.FromResult(false);
        }

        return SaveBufferToPathAsync(dialog.FileName, promptAlphaUpgrade: false);
    }

    private Task<bool> SaveBufferToPathAsync(string targetPath, bool promptAlphaUpgrade)
    {
        try
        {
            RawImageBuffer bufferToSave = _history.Current;

            if (bufferToSave.HasTransparency() && !_codecService.FormatSupportsAlpha(targetPath))
            {
                if (promptAlphaUpgrade)
                {
                    var ans = MessageBox.Show(
                        Window.GetWindow(this),
                        $"'{Path.GetFileName(targetPath)}' does not support transparency (e.g., after Remove Background).\n\n" +
                        "Yes = Save As PNG to preserve transparency\n" +
                        "No = Flatten transparency onto White and overwrite original file\n" +
                        "Cancel = Abort save",
                        "Transparency Format Warning",
                        MessageBoxButton.YesNoCancel,
                        MessageBoxImage.Warning);

                    if (ans == MessageBoxResult.Cancel) return Task.FromResult(false);
                    if (ans == MessageBoxResult.Yes) return SaveAsAsync();
                }

                // Flatten transparent pixels onto white for non-alpha format
                bufferToSave = _operationRegistry.Execute("fill_bg", bufferToSave, new ImageOperationOptions { ColorHex = "#FFFFFF" });
            }

            _codecService.SaveToFile(bufferToSave, targetPath);
            _imageCache?.Invalidate(targetPath);
            _filePath = targetPath;
            _history.MarkSaved();
            UpdateDirtyState(false);
            SyncEditorPanelState();

            StatusChanged?.Invoke(this, $"Saved image: {Path.GetFileName(targetPath)} ({bufferToSave.Width} × {bufferToSave.Height} px)");
            FileSaved?.Invoke(this, targetPath);
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            MessageBox.Show(Window.GetWindow(this), ex.Message, "Save Image Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusChanged?.Invoke(this, $"Save failed: {ex.Message}");
            return Task.FromResult(false);
        }
    }

    private async Task ApplyOperationAsync(ImageOperationRequest request)
    {
        if (_isBusy || !_history.IsInitialized) return;
        _isBusy = true;
        _previewGeneration++;

        try
        {
            var baseBuffer = _history.Current;
            StatusChanged?.Invoke(this, $"Applying {request.Label}...");

            var result = await Task.Run(() => _operationRegistry.Execute(request.OperationId, baseBuffer, request.Options));
            _history.Push(result, request.Label);

            bool sizeChanged = result.Width != baseBuffer.Width || result.Height != baseBuffer.Height;
            DisplayBuffer(result, preserveZoom: !sizeChanged);
            if (sizeChanged)
            {
                ClearSelection();
            }

            UpdateDirtyState(_history.IsDirty);
            SyncEditorPanelState();
            StatusChanged?.Invoke(this, $"Applied {request.Label} ({result.Width} × {result.Height} px)");
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke(this, $"Operation failed: {ex.Message}");
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task PreviewOperationAsync(ImageOperationRequest request)
    {
        if (!_history.IsInitialized || _isBusy) return;
        int gen = ++_previewGeneration;

        try
        {
            var baseBuffer = _history.Current;
            var preview = await Task.Run(() => _operationRegistry.Execute(request.OperationId, baseBuffer, request.Options));
            if (gen != _previewGeneration) return;

            DisplayBuffer(preview, preserveZoom: true);
            StatusChanged?.Invoke(this, $"Preview: {request.Label} (click Apply to commit or Cancel Prev.)");
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke(this, $"Preview error: {ex.Message}");
        }
    }

    private void RestoreCommittedBitmap()
    {
        if (!_history.IsInitialized) return;
        _previewGeneration++;
        DisplayBuffer(_history.Current, preserveZoom: true);
        StatusChanged?.Invoke(this, $"Ready ({_history.Current.Width} × {_history.Current.Height} px)");
    }

    private void PerformUndo()
    {
        var prev = _history.Undo();
        if (prev is null) return;
        ctrl_image_editor.ClearPreviewState();
        DisplayBuffer(prev, preserveZoom: true);
        ClearSelection();
        UpdateDirtyState(_history.IsDirty);
        SyncEditorPanelState();
        StatusChanged?.Invoke(this, $"Undo → {_history.CurrentLabel} ({prev.Width} × {prev.Height} px)");
    }

    private void PerformRedo()
    {
        var next = _history.Redo();
        if (next is null) return;
        ctrl_image_editor.ClearPreviewState();
        DisplayBuffer(next, preserveZoom: true);
        ClearSelection();
        UpdateDirtyState(_history.IsDirty);
        SyncEditorPanelState();
        StatusChanged?.Invoke(this, $"Redo → {_history.CurrentLabel} ({next.Width} × {next.Height} px)");
    }

    private void PerformReset()
    {
        if (!_history.IsInitialized) return;
        var orig = _history.ResetToOriginal();
        ctrl_image_editor.ResetSlidersToNeutral();
        DisplayBuffer(orig, preserveZoom: false);
        ClearSelection();
        UpdateDirtyState(_history.IsDirty);
        SyncEditorPanelState();
        StatusChanged?.Invoke(this, $"Reset to original ({orig.Width} × {orig.Height} px)");
    }

    private void DisplayBuffer(RawImageBuffer buffer, bool preserveZoom)
    {
        var bmp = (BitmapSource)_codecService.ToBitmapSource(buffer);
        DisplayBitmap(bmp, fitToWindow: !preserveZoom);
    }

    private void DisplayBitmap(BitmapSource bitmap, bool fitToWindow)
    {
        _bitmap = bitmap;
        img_viewer_surface.Source = bitmap;
        canvas_image_overlay.Width = bitmap.PixelWidth;
        canvas_image_overlay.Height = bitmap.PixelHeight;
        border_img_checkerboard.Width = bitmap.PixelWidth;
        border_img_checkerboard.Height = bitmap.PixelHeight;
        if (fitToWindow)
        {
            FitToWindow();
        }
    }

    private void SyncEditorPanelState()
    {
        if (!_history.IsInitialized) return;
        var cur = _history.Current;
        ctrl_image_editor.UpdateImageState(cur.Width, cur.Height, _history.CanUndo, _history.CanRedo, _history.UndoCount, _history.IsDirty);
    }

    private void UpdateDirtyState(bool isDirty)
    {
        if (_hasUnsavedChanges == isDirty) return;
        _hasUnsavedChanges = isDirty;
        DirtyStateChanged?.Invoke(this, isDirty);
    }

    private void UpdateCanvasCursor()
    {
        if (grid_image_canvas is null) return;
        if (_isEditMode && ctrl_image_editor.IsEyedropperActive)
        {
            grid_image_canvas.Cursor = Cursors.Pen;
        }
        else if (btn_img_pan_mode.IsChecked == true)
        {
            grid_image_canvas.Cursor = Cursors.Hand;
        }
        else
        {
            grid_image_canvas.Cursor = Cursors.Cross;
        }
    }

    private void SetZoom(double newZoom)
    {
        _zoom = Math.Clamp(newZoom, 0.1, 8.0);
        scale_image.ScaleX = _zoom;
        scale_image.ScaleY = _zoom;
        lbl_img_zoom.Text = $"{_zoom * 100:F0}%";
    }

    private void FitToWindow()
    {
        if (_bitmap is null || sv_image_scroll.ViewportWidth <= 0 || sv_image_scroll.ViewportHeight <= 0)
        {
            SetZoom(1.0);
            return;
        }

        double scaleX = (sv_image_scroll.ViewportWidth - 24) / _bitmap.PixelWidth;
        double scaleY = (sv_image_scroll.ViewportHeight - 24) / _bitmap.PixelHeight;
        SetZoom(Math.Min(1.0, Math.Min(scaleX, scaleY)));
    }

    private void OnZoomInClick(object sender, RoutedEventArgs e) => SetZoom(_zoom * 1.25);
    private void OnZoomOutClick(object sender, RoutedEventArgs e) => SetZoom(_zoom / 1.25);
    private void OnZoomActualClick(object sender, RoutedEventArgs e) => SetZoom(1.0);
    private void OnZoomFitClick(object sender, RoutedEventArgs e) => FitToWindow();
    private void OnPanModeChanged(object sender, RoutedEventArgs e) => UpdateCanvasCursor();

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            SetZoom(e.Delta > 0 ? _zoom * 1.15 : _zoom / 1.15);
            e.Handled = true;
        }
    }

    private void OnCanvasPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_bitmap is null) return;
        if (e.ChangedButton == MouseButton.Middle)
        {
            StartPan(e.GetPosition(sv_image_scroll));
            e.Handled = true;
        }
    }

    private void OnCanvasPreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle && _isPanning)
        {
            StopPan();
            e.Handled = true;
        }
    }

    private void OnCanvasMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_bitmap is null) return;
        Focus();

        // Eyedropper color sampling in Edit Mode
        if (_isEditMode && ctrl_image_editor.IsEyedropperActive && _history.IsInitialized)
        {
            Point pt = e.GetPosition(grid_image_canvas);
            int px = Math.Clamp((int)Math.Floor(pt.X), 0, _history.Current.Width - 1);
            int py = Math.Clamp((int)Math.Floor(pt.Y), 0, _history.Current.Height - 1);
            var color = _history.Current.GetPixel(px, py);
            ctrl_image_editor.SetPickedColor(px, py, color);
            StatusChanged?.Invoke(this, $"Picked color {color.ToHex()} at ({px}, {py})");
            e.Handled = true;
            return;
        }

        if (!_isEditMode && ClickToCopyEnabled)
        {
            OnCopyFullImageClick(sender, e);
            return;
        }

        if (btn_img_pan_mode.IsChecked == true || Keyboard.IsKeyDown(Key.Space))
        {
            StartPan(e.GetPosition(sv_image_scroll));
            return;
        }

        _isDraggingSelection = true;
        _dragStart = e.GetPosition(grid_image_canvas);
        grid_image_canvas.CaptureMouse();
        UpdateSelection(_dragStart, _dragStart);
    }

    private void OnCanvasMouseMove(object sender, MouseEventArgs e)
    {
        if (_isPanning)
        {
            Point current = e.GetPosition(sv_image_scroll);
            double dx = current.X - _panStartScreen.X;
            double dy = current.Y - _panStartScreen.Y;
            sv_image_scroll.ScrollToHorizontalOffset(_panStartHOffset - dx);
            sv_image_scroll.ScrollToVerticalOffset(_panStartVOffset - dy);
            return;
        }

        if (!_isDraggingSelection || _bitmap is null) return;
        Point pos = e.GetPosition(grid_image_canvas);
        UpdateSelection(_dragStart, pos);
    }

    private void OnCanvasMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isPanning)
        {
            StopPan();
            return;
        }

        if (!_isDraggingSelection) return;
        _isDraggingSelection = false;
        grid_image_canvas.ReleaseMouseCapture();
        Point end = e.GetPosition(grid_image_canvas);
        UpdateSelection(_dragStart, end);
    }

    private void StartPan(Point startScreen)
    {
        _isPanning = true;
        _panStartScreen = startScreen;
        _panStartHOffset = sv_image_scroll.HorizontalOffset;
        _panStartVOffset = sv_image_scroll.VerticalOffset;
        grid_image_canvas.Cursor = Cursors.ScrollAll;
        grid_image_canvas.CaptureMouse();
    }

    private void StopPan()
    {
        _isPanning = false;
        grid_image_canvas.ReleaseMouseCapture();
        UpdateCanvasCursor();
    }

    private void UpdateSelection(Point start, Point end)
    {
        if (_bitmap is null) return;

        _currentRegion = ImageRegionCalculator.FromDisplayCoordinates(
            start.X,
            start.Y,
            end.X,
            end.Y,
            _bitmap.PixelWidth,
            _bitmap.PixelHeight,
            _bitmap.PixelWidth,
            _bitmap.PixelHeight);

        if (_currentRegion.IsEmpty)
        {
            ClearSelection();
            return;
        }

        Canvas.SetLeft(rect_image_selection, _currentRegion.X);
        Canvas.SetTop(rect_image_selection, _currentRegion.Y);
        rect_image_selection.Width = _currentRegion.Width;
        rect_image_selection.Height = _currentRegion.Height;
        rect_image_selection.Visibility = Visibility.Visible;

        btn_img_copy_region.IsEnabled = true;
        btn_img_clear_sel.IsEnabled = true;
        lbl_img_selection.Text = $"Region: ({_currentRegion.X}, {_currentRegion.Y}) {_currentRegion.Width} × {_currentRegion.Height} px";
        ctrl_image_editor.UpdateSelection(_currentRegion);
    }

    private void ClearSelection()
    {
        _currentRegion = new ImageRegion(0, 0, 0, 0);
        rect_image_selection.Visibility = Visibility.Collapsed;
        btn_img_copy_region.IsEnabled = false;
        btn_img_clear_sel.IsEnabled = false;
        lbl_img_selection.Text = "Drag on image to select region";
        ctrl_image_editor.UpdateSelection(_currentRegion);
    }

    private void OnClearSelectionClick(object sender, RoutedEventArgs e) => ClearSelection();

    private void OnCopyFullImageClick(object sender, RoutedEventArgs e)
    {
        if (_bitmap is null || _clipboard is null) return;
        _clipboard.SetImage(_bitmap);
        StatusChanged?.Invoke(this, $"Copied full image ({_bitmap.PixelWidth} × {_bitmap.PixelHeight} px)");
    }

    private void OnCopyRegionClick(object sender, RoutedEventArgs e) => CopySelectedRegion();

    private void CopySelectedRegion()
    {
        if (_bitmap is null || _clipboard is null || _currentRegion.IsEmpty) return;
        _clipboard.SetImageRegion(_bitmap, _currentRegion);
        StatusChanged?.Invoke(this, $"Copied image region ({_currentRegion.Width} × {_currentRegion.Height} px)");
    }

    private async void OnControlKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.C && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            if (!_currentRegion.IsEmpty) CopySelectedRegion();
            else OnCopyFullImageClick(sender, e);
            e.Handled = true;
        }
        else if (_isEditMode && e.Key == Key.Z && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            PerformUndo();
            e.Handled = true;
        }
        else if (_isEditMode && e.Key == Key.Y && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            PerformRedo();
            e.Handled = true;
        }
        else if (_isEditMode && e.Key == Key.S && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            e.Handled = true;
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) await SaveAsAsync();
            else await SaveAsync();
        }
        else if (e.Key == Key.Escape)
        {
            ClearSelection();
        }
    }
}
