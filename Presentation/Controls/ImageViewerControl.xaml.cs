using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Services;

namespace TinyFileViewer.Presentation.Controls;

public partial class ImageViewerControl : UserControl, IDocumentViewerControl
{
    private BitmapSource? _bitmap;
    private WpfClipboardService? _clipboard;
    private double _zoom = 1.0;
    private bool _isDraggingSelection;
    private bool _isPanning;
    private Point _dragStart;
    private Point _panStartScreen;
    private double _panStartHOffset;
    private double _panStartVOffset;
    private ImageRegion _currentRegion;

    public bool ClickToCopyEnabled { get; set; }
    public event EventHandler<string>? StatusChanged;

    public ImageViewerControl()
    {
        InitializeComponent();
    }

    public void RefreshTheme() { }

    public void LoadImage(BitmapSource bitmap, WpfClipboardService clipboard)
    {
        _bitmap = bitmap;
        _clipboard = clipboard;
        img_viewer_surface.Source = bitmap;
        canvas_image_overlay.Width = bitmap.PixelWidth;
        canvas_image_overlay.Height = bitmap.PixelHeight;
        ClearSelection();
        FitToWindow();
        StatusChanged?.Invoke(this, $"Loaded image: {bitmap.PixelWidth} × {bitmap.PixelHeight} px");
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

    private void OnPanModeChanged(object sender, RoutedEventArgs e)
    {
        if (grid_image_canvas is null) return;
        grid_image_canvas.Cursor = btn_img_pan_mode.IsChecked == true ? Cursors.Hand : Cursors.Cross;
    }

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

        if (ClickToCopyEnabled)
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
        grid_image_canvas.Cursor = btn_img_pan_mode.IsChecked == true ? Cursors.Hand : Cursors.Cross;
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
    }

    private void ClearSelection()
    {
        _currentRegion = new ImageRegion(0, 0, 0, 0);
        rect_image_selection.Visibility = Visibility.Collapsed;
        btn_img_copy_region.IsEnabled = false;
        btn_img_clear_sel.IsEnabled = false;
        lbl_img_selection.Text = "Drag on image to select region";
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

    private void OnControlKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.C && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            if (!_currentRegion.IsEmpty)
            {
                CopySelectedRegion();
            }
            else
            {
                OnCopyFullImageClick(sender, e);
            }
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            ClearSelection();
        }
    }
}
