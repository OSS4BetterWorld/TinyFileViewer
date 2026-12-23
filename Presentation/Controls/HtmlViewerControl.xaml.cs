using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using TinyFileViewer.Application.Interfaces;

namespace TinyFileViewer.Presentation.Controls;

public partial class HtmlViewerControl : UserControl, IDocumentViewerControl, IDisposable
{
    private string? _filePath;
    private double _zoom = 1.0;
    private bool _webViewReady;
    private bool _disposed;

    public bool ClickToCopyEnabled { get; set; }

    public event EventHandler<string>? StatusChanged;

    public HtmlViewerControl()
    {
        InitializeComponent();
    }

    public async Task LoadFileAsync(string filePath)
    {
        _filePath = Path.GetFullPath(filePath);
        long size = new FileInfo(_filePath).Length;
        lbl_html_info.Text = $"HTML • {FormatBytes(size)} (Read-Only)";

        try
        {
            await wv_html_preview.EnsureCoreWebView2Async();
            _webViewReady = true;
            wv_html_preview.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
            wv_html_preview.CoreWebView2.Settings.IsStatusBarEnabled = false;
            wv_html_preview.Source = new Uri(_filePath);
            StatusChanged?.Invoke(this, $"Rendered HTML: {Path.GetFileName(_filePath)}");
        }
        catch (Exception ex)
        {
            _webViewReady = false;
            await ShowSourceFallbackAsync();
            StatusChanged?.Invoke(this, $"WebView2 unavailable ({ex.Message}); showing HTML source");
        }
    }

    public void RefreshTheme()
    {
        // HTML documents render their own CSS; source view uses DynamicResource brushes.
    }

    private async void OnToggleSourceClick(object sender, RoutedEventArgs e)
    {
        bool showSource = btn_html_toggle_source.IsChecked == true;
        if (showSource)
        {
            await ShowSourceFallbackAsync();
        }
        else if (_webViewReady)
        {
            txt_html_source.Visibility = Visibility.Collapsed;
            wv_html_preview.Visibility = Visibility.Visible;
        }
        else
        {
            btn_html_toggle_source.IsChecked = true;
        }
    }

    private async Task ShowSourceFallbackAsync()
    {
        if (_filePath is not null && File.Exists(_filePath))
        {
            txt_html_source.Text = await File.ReadAllTextAsync(_filePath);
        }
        wv_html_preview.Visibility = Visibility.Collapsed;
        txt_html_source.Visibility = Visibility.Visible;
        btn_html_toggle_source.IsChecked = true;
    }

    private async void OnReloadClick(object sender, RoutedEventArgs e)
    {
        if (_webViewReady)
        {
            wv_html_preview.Reload();
            StatusChanged?.Invoke(this, "Reloaded HTML preview");
        }
        else
        {
            await ShowSourceFallbackAsync();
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
            StatusChanged?.Invoke(this, $"Could not open in browser: {ex.Message}");
        }
    }

    private void OnZoomOutClick(object sender, RoutedEventArgs e) => ApplyZoom(_zoom - 0.1);

    private void OnZoomInClick(object sender, RoutedEventArgs e) => ApplyZoom(_zoom + 0.1);

    private void OnZoomResetClick(object sender, RoutedEventArgs e) => ApplyZoom(1.0);

    private void ApplyZoom(double targetZoom)
    {
        _zoom = Math.Clamp(targetZoom, 0.5, 2.5);
        wv_html_preview.ZoomFactor = _zoom;
        txt_html_source.FontSize = 13.0 * _zoom;
        lbl_html_zoom.Text = $"{Math.Round(_zoom * 100)}%";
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
        wv_html_preview.Dispose();
    }
}
