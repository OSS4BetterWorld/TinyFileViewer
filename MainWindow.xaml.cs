using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Application.Telemetry;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Files;
using TinyFileViewer.Infrastructure.Parsing;
using TinyFileViewer.Infrastructure.Services;
using TinyFileViewer.Infrastructure.Themes;

namespace TinyFileViewer;

public partial class MainWindow : Window
{
    private readonly IFileTypeDetector _fileTypeDetector = new FileTypeDetector();
    private readonly ICsvParser _csvParser = new Rfc4180CsvParser();
    private readonly IMarkdownParser _markdownParser = new SimpleMarkdownParser();
    private readonly WpfClipboardService _clipboardService = new();
    private readonly ImageCacheService _imageCache = new(16);
    private readonly IThemeManager _themeManager = new ThemeManager();
    private readonly List<string> _recentFiles = [];

    private IDisposable? _activeSource;
    private bool _isUpdatingCombos;

    public MainWindow()
    {
        InitializeComponent();
        InitializeThemes();
        WireStatusEvents();

        Loaded += async (_, _) =>
        {
            string[] args = Environment.GetCommandLineArgs();
            if (args.Length > 1 && File.Exists(args[1]))
            {
                await OpenFileAsync(args[1]);
            }
        };

        Closed += (_, _) =>
        {
            _activeSource?.Dispose();
            _imageCache.Clear();
        };
    }

    private void InitializeThemes()
    {
        RefreshThemeCombo();
    }

    private void RefreshThemeCombo()
    {
        _isUpdatingCombos = true;
        cmb_theme_selector.ItemsSource = _themeManager.AvailableThemes.Select(t => t.DisplayName).ToList();
        cmb_theme_selector.SelectedItem = _themeManager.CurrentTheme.DisplayName;
        _isUpdatingCombos = false;
    }

    private void WireStatusEvents()
    {
        ctrl_text_viewer.StatusChanged += (_, msg) => lbl_status_message.Text = msg;
        ctrl_markdown_viewer.StatusChanged += (_, msg) => lbl_status_message.Text = msg;
        ctrl_csv_viewer.StatusChanged += (_, msg) => lbl_status_message.Text = msg;
        ctrl_image_viewer.StatusChanged += (_, msg) => lbl_status_message.Text = msg;
    }

    private async void OnOpenFileClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open File",
            Filter = "All Supported|*.md;*.markdown;*.csv;*.tsv;*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.tif;*.tiff;*.txt;*.log;*.json;*.xml;*.cs|" +
                     "Markdown (*.md;*.markdown)|*.md;*.markdown|" +
                     "CSV / TSV (*.csv;*.tsv)|*.csv;*.tsv|" +
                     "Images (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.tif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.tif;*.tiff|" +
                     "All Files (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) == true)
        {
            await OpenFileAsync(dialog.FileName);
        }
    }

    public async Task OpenFileAsync(string filePath)
    {
        if (!File.Exists(filePath))
        {
            lbl_status_message.Text = $"File not found: {filePath}";
            return;
        }

        using var span = ViewerTelemetry.StartSpan("MainWindow.OpenFile", Path.GetFileName(filePath));

        try
        {
            lbl_status_message.Text = "Indexing & loading...";
            _activeSource?.Dispose();
            _activeSource = null;

            FileKind kind = _fileTypeDetector.Detect(filePath);
            HideAllViewers();

            switch (kind)
            {
                case FileKind.Image:
                {
                    var bmp = _imageCache.LoadImage(filePath);
                    ctrl_image_viewer.LoadImage(bmp, _clipboardService);
                    ctrl_image_viewer.Visibility = Visibility.Visible;
                    break;
                }
                case FileKind.Csv:
                {
                    var textSource = await PagedTextFileSource.OpenAsync(filePath);
                    var csvSource = new VirtualizedCsvSource(textSource, _csvParser);
                    _activeSource = csvSource;
                    ctrl_csv_viewer.LoadSource(csvSource, _csvParser, _clipboardService);
                    ctrl_csv_viewer.Visibility = Visibility.Visible;
                    break;
                }
                case FileKind.Markdown:
                {
                    var textSource = await PagedTextFileSource.OpenAsync(filePath);
                    _activeSource = textSource;
                    await ctrl_markdown_viewer.LoadSourceAsync(textSource, _markdownParser, _clipboardService);
                    ctrl_markdown_viewer.Visibility = Visibility.Visible;
                    break;
                }
                default:
                {
                    var textSource = await PagedTextFileSource.OpenAsync(filePath);
                    _activeSource = textSource;
                    ctrl_text_viewer.LoadSource(textSource, _clipboardService);
                    ctrl_text_viewer.Visibility = Visibility.Visible;
                    break;
                }
            }

            lbl_file_kind.Text = kind.ToString().ToUpperInvariant();
            badge_file_kind.Visibility = Visibility.Visible;
            lbl_file_path.Text = filePath;
            Title = $"Tiny File Viewer — {Path.GetFileName(filePath)}";
            AddRecentFile(filePath);
        }
        catch (Exception ex)
        {
            lbl_status_message.Text = $"Error: {ex.Message}";
            MessageBox.Show(this, ex.Message, "Failed to Open File", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void HideAllViewers()
    {
        pnl_welcome.Visibility = Visibility.Collapsed;
        ctrl_text_viewer.Visibility = Visibility.Collapsed;
        ctrl_markdown_viewer.Visibility = Visibility.Collapsed;
        ctrl_csv_viewer.Visibility = Visibility.Collapsed;
        ctrl_image_viewer.Visibility = Visibility.Collapsed;
    }

    private void AddRecentFile(string filePath)
    {
        _recentFiles.RemoveAll(p => string.Equals(p, filePath, StringComparison.OrdinalIgnoreCase));
        _recentFiles.Insert(0, filePath);
        if (_recentFiles.Count > 12)
        {
            _recentFiles.RemoveAt(_recentFiles.Count - 1);
        }

        _isUpdatingCombos = true;
        cmb_recent_files.ItemsSource = _recentFiles.ToList();
        cmb_recent_files.SelectedItem = filePath;
        _isUpdatingCombos = false;
    }

    private async void OnRecentFileSelected(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingCombos) return;
        if (cmb_recent_files.SelectedItem is string path)
        {
            await OpenFileAsync(path);
        }
    }

    private void OnThemeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingCombos) return;
        if (cmb_theme_selector.SelectedItem is string displayName)
        {
            var theme = _themeManager.AvailableThemes.FirstOrDefault(t => t.DisplayName == displayName);
            if (theme is not null)
            {
                _themeManager.ApplyTheme(theme.Name);
                ctrl_markdown_viewer.RefreshTheme();
                lbl_status_message.Text = $"Theme switched to {theme.DisplayName}";
            }
        }
    }

    private void OnAddCustomThemeClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select Custom Theme XAML",
            Filter = "XAML ResourceDictionary (*.xaml)|*.xaml"
        };

        if (dialog.ShowDialog(this) == true)
        {
            try
            {
                string name = Path.GetFileNameWithoutExtension(dialog.FileName);
                var info = _themeManager.RegisterCustomTheme(name, name, dialog.FileName);
                _themeManager.ApplyTheme(info.Name);
                RefreshThemeCombo();
                ctrl_markdown_viewer.RefreshTheme();
                lbl_status_message.Text = $"Loaded custom theme '{info.DisplayName}'";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Invalid Theme File", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private void OnWindowDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnWindowDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
        {
            await OpenFileAsync(files[0]);
        }
    }
}
