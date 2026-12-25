using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using TinyFileViewer.Application.Interfaces;

namespace TinyFileViewer.Presentation.Controls;

public partial class HtmlViewerControl : UserControl, IEditableDocumentControl, IDisposable
{
    private const int MaxLivePreviewChars = 1_500_000;

    private ILineIndexedFileSource? _source;
    private string? _filePath;
    private double _zoom = 1.0;
    private bool _webViewReady;
    private bool _webViewInitStarted;
    private bool _isEditMode;
    private bool _disposed;
    private readonly DispatcherTimer _livePreviewTimer;

    private bool _clickToCopyEnabled;
    public bool ClickToCopyEnabled
    {
        get => _clickToCopyEnabled;
        set
        {
            _clickToCopyEnabled = value;
            ctrl_html_source.ClickToCopyEnabled = value;
        }
    }

    public bool IsEditMode => _isEditMode;
    public bool HasUnsavedChanges => ctrl_html_source.HasUnsavedChanges;

    public event EventHandler<string>? StatusChanged;
    public event EventHandler<bool>? DirtyStateChanged;
    public event EventHandler<bool>? EditModeChanged;
    public event EventHandler<string>? FileSaved;

    public HtmlViewerControl()
    {
        InitializeComponent();

        _livePreviewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _livePreviewTimer.Tick += (_, _) =>
        {
            _livePreviewTimer.Stop();
            RenderLivePreviewHtml(ctrl_html_source.CurrentEditorText);
        };

        ctrl_html_source.StatusChanged += (_, msg) => StatusChanged?.Invoke(this, msg);
        ctrl_html_source.DirtyStateChanged += (_, dirty) => DirtyStateChanged?.Invoke(this, dirty);
        ctrl_html_source.FileSaved += (_, path) =>
        {
            _filePath = Path.GetFullPath(path);
            RenderLivePreviewHtml(ctrl_html_source.CurrentEditorText);
            FileSaved?.Invoke(this, path);
        };
        ctrl_html_source.EditorTextChanged += (_, _) =>
        {
            if (_isEditMode && btn_html_split_preview.IsChecked == true)
            {
                _livePreviewTimer.Stop();
                _livePreviewTimer.Start();
            }
        };

        Loaded += async (_, _) =>
        {
            if (!_webViewInitStarted && !_disposed && !string.IsNullOrEmpty(_filePath))
            {
                await InitializeWebViewAndNavigateAsync(_filePath);
            }
        };
    }

    public async Task LoadSourceAsync(
        ILineIndexedFileSource source,
        IClipboardService clipboard,
        ISyntaxHighlighter? syntaxHighlighter = null,
        ITextDocumentService? textDocumentService = null)
    {
        _source = source;
        _filePath = Path.GetFullPath(source.FilePath);
        lbl_html_info.Text = $"HTML • {FormatBytes(source.SizeBytes)}";

        ctrl_html_source.LoadSource(
            source,
            clipboard,
            syntaxHighlighter: syntaxHighlighter,
            autoDetectSyntax: true,
            textDocumentService: textDocumentService);

        if (IsLoaded)
        {
            await InitializeWebViewAndNavigateAsync(_filePath);
        }
        else
        {
            ShowSourceMode();
        }
    }

    public async Task LoadFileAsync(string filePath)
    {
        _filePath = Path.GetFullPath(filePath);
        long size = new FileInfo(_filePath).Length;
        lbl_html_info.Text = $"HTML • {FormatBytes(size)}";
        await InitializeWebViewAndNavigateAsync(_filePath);
    }

    public Task RefreshViewSourceAsync(ILineIndexedFileSource newSource)
    {
        _source = newSource;
        _filePath = Path.GetFullPath(newSource.FilePath);
        lbl_html_info.Text = $"HTML • {FormatBytes(newSource.SizeBytes)}";
        ctrl_html_source.RefreshViewSource(newSource);

        if (!_isEditMode && _webViewReady)
        {
            wv_html_preview.Source = new Uri(_filePath);
        }

        return Task.CompletedTask;
    }

    private async Task InitializeWebViewAndNavigateAsync(string fullPath)
    {
        if (_disposed || _webViewInitStarted) return;
        _webViewInitStarted = true;

        try
        {
            string userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TinyFileViewer",
                "WebView2");
            Directory.CreateDirectory(userDataFolder);
            var env = await CoreWebView2Environment.CreateAsync(userDataFolder: userDataFolder);
            if (_disposed) return;

            await wv_html_preview.EnsureCoreWebView2Async(env);
            if (_disposed) return;

            _webViewReady = true;
            wv_html_preview.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
            wv_html_preview.CoreWebView2.Settings.IsStatusBarEnabled = false;
            wv_html_preview.Source = new Uri(fullPath);
            if (!_isEditMode)
            {
                ShowPreviewMode();
            }
            StatusChanged?.Invoke(this, $"Rendered HTML: {Path.GetFileName(fullPath)}");
        }
        catch (Exception ex)
        {
            _webViewReady = false;
            if (!_disposed)
            {
                ShowSourceMode();
                StatusChanged?.Invoke(this, $"WebView2 unavailable ({ex.Message}); showing HTML source");
            }
        }
    }

    public async Task<bool> SetEditModeAsync(bool enabled)
    {
        if (_source is null) return false;
        if (_isEditMode == enabled) return true;

        bool ok = await ctrl_html_source.SetEditModeAsync(enabled);
        if (!ok) return false;

        _isEditMode = enabled;
        btn_html_split_preview.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        btn_html_mode_preview.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;
        btn_html_mode_source.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;

        if (enabled)
        {
            ApplyEditSplitLayout();
            if (btn_html_split_preview.IsChecked == true)
            {
                RenderLivePreviewHtml(ctrl_html_source.CurrentEditorText);
            }
        }
        else
        {
            _livePreviewTimer.Stop();
            if (_webViewReady && !string.IsNullOrEmpty(_filePath))
            {
                wv_html_preview.Source = new Uri(_filePath);
                ShowPreviewMode();
            }
            else
            {
                ShowSourceMode();
            }
        }

        EditModeChanged?.Invoke(this, enabled);
        return true;
    }

    public Task<bool> SaveAsync() => ctrl_html_source.SaveAsync();
    public Task<bool> SaveAsAsync() => ctrl_html_source.SaveAsAsync();
    public Task<bool> ConfirmDiscardOrSaveAsync() => ctrl_html_source.ConfirmDiscardOrSaveAsync();

    public void RefreshTheme()
    {
        ctrl_html_source.RefreshTheme();
    }

    private void OnShowPreviewClick(object sender, RoutedEventArgs e)
    {
        if (_isEditMode) return;
        if (_webViewReady)
        {
            ShowPreviewMode();
        }
        else
        {
            StatusChanged?.Invoke(this, "WebView2 preview is unavailable on this system");
            ShowSourceMode();
        }
    }

    private void OnShowSourceClick(object sender, RoutedEventArgs e)
    {
        if (_isEditMode) return;
        ShowSourceMode();
    }

    private void OnSplitPreviewToggled(object sender, RoutedEventArgs e)
    {
        if (!_isEditMode) return;
        ApplyEditSplitLayout();
        if (btn_html_split_preview.IsChecked == true)
        {
            RenderLivePreviewHtml(ctrl_html_source.CurrentEditorText);
        }
    }

    private void ShowPreviewMode()
    {
        col_html_editor.Width = new GridLength(0);
        col_html_splitter.Width = new GridLength(0);
        col_html_preview.Width = new GridLength(1, GridUnitType.Star);
        ctrl_html_source.Visibility = Visibility.Collapsed;
        splitter_html_live.Visibility = Visibility.Collapsed;
        wv_html_preview.Visibility = Visibility.Visible;

        btn_html_mode_preview.Style = (Style)FindResource("sc_btn_primary");
        btn_html_mode_preview.Tag = "sc_btn_primary";
        btn_html_mode_source.Style = (Style)FindResource("sc_btn");
        btn_html_mode_source.Tag = "sc_btn";
    }

    private void ShowSourceMode()
    {
        col_html_editor.Width = new GridLength(1, GridUnitType.Star);
        col_html_splitter.Width = new GridLength(0);
        col_html_preview.Width = new GridLength(0);
        ctrl_html_source.Visibility = Visibility.Visible;
        splitter_html_live.Visibility = Visibility.Collapsed;
        wv_html_preview.Visibility = Visibility.Collapsed;

        btn_html_mode_source.Style = (Style)FindResource("sc_btn_primary");
        btn_html_mode_source.Tag = "sc_btn_primary";
        btn_html_mode_preview.Style = (Style)FindResource("sc_btn");
        btn_html_mode_preview.Tag = "sc_btn";
    }

    private void ApplyEditSplitLayout()
    {
        bool split = btn_html_split_preview.IsChecked == true && _webViewReady;
        ctrl_html_source.Visibility = Visibility.Visible;
        if (split)
        {
            col_html_editor.Width = new GridLength(1, GridUnitType.Star);
            col_html_splitter.Width = new GridLength(4);
            col_html_preview.Width = new GridLength(1, GridUnitType.Star);
            splitter_html_live.Visibility = Visibility.Visible;
            wv_html_preview.Visibility = Visibility.Visible;
        }
        else
        {
            col_html_editor.Width = new GridLength(1, GridUnitType.Star);
            col_html_splitter.Width = new GridLength(0);
            col_html_preview.Width = new GridLength(0);
            splitter_html_live.Visibility = Visibility.Collapsed;
            wv_html_preview.Visibility = Visibility.Collapsed;
        }
    }

    private void RenderLivePreviewHtml(string html)
    {
        if (!_webViewReady) return;

        string content = html ?? string.Empty;
        if (content.Length > MaxLivePreviewChars)
        {
            StatusChanged?.Invoke(this, "HTML exceeds live preview size limit; save to reload from disk");
            return;
        }

        try
        {
            wv_html_preview.NavigateToString(content);
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke(this, $"Live preview skipped: {ex.Message}");
        }
    }

    private void OnReloadClick(object sender, RoutedEventArgs e)
    {
        if (_isEditMode && btn_html_split_preview.IsChecked == true)
        {
            RenderLivePreviewHtml(ctrl_html_source.CurrentEditorText);
            StatusChanged?.Invoke(this, "Refreshed live HTML preview");
            return;
        }

        if (_webViewReady)
        {
            wv_html_preview.Reload();
            StatusChanged?.Invoke(this, "Reloaded HTML preview");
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
        _livePreviewTimer.Stop();
        wv_html_preview.Dispose();
    }
}
