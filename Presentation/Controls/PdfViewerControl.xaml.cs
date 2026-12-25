using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using TinyFileViewer.Application.Interfaces;

namespace TinyFileViewer.Presentation.Controls;

public partial class PdfViewerControl : UserControl, IDocumentViewerControl, IDisposable
{
    private string? _filePath;
    private double _zoom = 1.0;
    private bool _webViewReady;
    private bool _disposed;

    public bool ClickToCopyEnabled { get; set; }

    public event EventHandler<string>? StatusChanged;

    public PdfViewerControl()
    {
        InitializeComponent();
    }

    public async Task LoadFileAsync(string filePath)
    {
        _filePath = Path.GetFullPath(filePath);
        long size = new FileInfo(_filePath).Length;
        lbl_pdf_info.Text = $"PDF • {FormatBytes(size)} (Read-Only)";

        try
        {
            await wv_pdf_preview.EnsureCoreWebView2Async();
            _webViewReady = true;
            wv_pdf_preview.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
            wv_pdf_preview.CoreWebView2.Settings.IsStatusBarEnabled = false;
            wv_pdf_preview.Source = new Uri(_filePath);
            StatusChanged?.Invoke(this, $"Loaded PDF: {Path.GetFileName(_filePath)}");
        }
        catch (Exception ex)
        {
            _webViewReady = false;
            wv_pdf_preview.Visibility = Visibility.Collapsed;
            lbl_pdf_fallback_reason.Text = $"Could not initialize embedded PDF viewer: {ex.Message}";
            sp_pdf_fallback.Visibility = Visibility.Visible;
            StatusChanged?.Invoke(this, $"PDF viewer fallback: {ex.Message}");
        }
    }

    public void PrepareForRename()
    {
        if (_webViewReady && wv_pdf_preview.CoreWebView2 is not null)
        {
            wv_pdf_preview.CoreWebView2.Navigate("about:blank");
        }
    }

    public void RefreshTheme()
    {
        // Embedded Chromium PDF viewer manages its own document surface.
    }

    private void OnReloadClick(object sender, RoutedEventArgs e)
    {
        if (_webViewReady)
        {
            wv_pdf_preview.Reload();
            StatusChanged?.Invoke(this, "Reloaded PDF");
        }
    }

    private void OnOpenExternalClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_filePath)) return;
        try
        {
            Process.Start(new ProcessStartInfo(_filePath) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke(this, $"Could not open PDF externally: {ex.Message}");
        }
    }

    private void OnZoomOutClick(object sender, RoutedEventArgs e) => ApplyZoom(_zoom - 0.1);

    private void OnZoomInClick(object sender, RoutedEventArgs e) => ApplyZoom(_zoom + 0.1);

    private void OnZoomResetClick(object sender, RoutedEventArgs e) => ApplyZoom(1.0);

    private void ApplyZoom(double targetZoom)
    {
        _zoom = Math.Clamp(targetZoom, 0.5, 2.5);
        wv_pdf_preview.ZoomFactor = _zoom;
        lbl_pdf_zoom.Text = $"{Math.Round(_zoom * 100)}%";
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        return $"{bytes / (1024.0 * 1024.0):F2} MB";
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        wv_pdf_preview.Dispose();
    }
}
