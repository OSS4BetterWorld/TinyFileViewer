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
using TinyFileViewer.Infrastructure.Persistence;
using TinyFileViewer.Infrastructure.Services;
using TinyFileViewer.Infrastructure.Themes;
using TinyFileViewer.Presentation.Controls;

namespace TinyFileViewer;

public partial class MainWindow : Window
{
    private sealed class DocumentTab
    {
        public string Id { get; } = Guid.NewGuid().ToString("N");
        public required string FilePath { get; init; }
        public required FileKind Kind { get; init; }
        public required UserControl ViewerControl { get; init; }
        public IDisposable? Source { get; init; }
        public string LastStatus { get; set; } = "Ready";
    }

    private readonly IFileTypeDetector _fileTypeDetector = new FileTypeDetector();
    private readonly ICsvParser _csvParser = new Rfc4180CsvParser();
    private readonly IMarkdownParser _markdownParser = new SimpleMarkdownParser();
    private readonly ISyntaxHighlighter _syntaxHighlighter = new CodeSyntaxHighlighter();
    private readonly WpfClipboardService _clipboardService = new();
    private readonly ImageCacheService _imageCache = new(16);
    private readonly IThemeManager _themeManager = new ThemeManager();
    private readonly IAppDataStore _appDataStore = new JsonAppDataStore();

    private readonly List<DocumentTab> _tabs = [];
    private DocumentTab? _activeTab;
    private bool _showingHome = true;
    private bool _isUpdatingCombos;

    public MainWindow()
    {
        InitializeComponent();
        _appDataStore.Load();
        InitializeThemes();
        InitializeWorkspacePicker();
        InitializeDocumentCenter();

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
            foreach (var tab in _tabs)
            {
                tab.Source?.Dispose();
            }
            _tabs.Clear();
            _imageCache.Clear();
        };
    }

    private void InitializeThemes()
    {
        _isUpdatingCombos = true;
        cmb_theme_selector.ItemsSource = _themeManager.AvailableThemes.Select(t => t.DisplayName).ToList();
        cmb_theme_selector.SelectedItem = _themeManager.CurrentTheme.DisplayName;
        _isUpdatingCombos = false;
    }

    private void InitializeWorkspacePicker()
    {
        ctrl_workspace_picker.Initialize(_appDataStore);
        ctrl_workspace_picker.ActiveWorkspaceChanged += (_, _) => ctrl_doc_center.OnWorkspaceChanged();
        ctrl_workspace_picker.StatusChanged += (_, msg) => lbl_status_message.Text = msg;
    }

    private void InitializeDocumentCenter()
    {
        ctrl_doc_center.Initialize(_appDataStore, _fileTypeDetector);
        ctrl_doc_center.OpenFileRequested += async (_, path) => await OpenFileAsync(path);
        ctrl_doc_center.OpenMultipleFilesRequested += async (_, paths) =>
        {
            foreach (string path in paths)
            {
                await OpenFileAsync(path);
            }
        };
        ctrl_doc_center.StatusChanged += (_, msg) => lbl_status_message.Text = msg;
    }

    private async void OnOpenFileClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open File(s)",
            Multiselect = true,
            Filter = "All Supported|*.md;*.markdown;*.csv;*.tsv;*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.tif;*.tiff;*.txt;*.log;*.json;*.xml;*.xaml;*.csproj;*.cs;*.py;*.js;*.jsx;*.ts;*.tsx;*.css;*.scss;*.html;*.htm;*.yaml;*.yml;*.ini;*.cfg;*.toml;*.sql;*.ps1;*.sh;*.go;*.rs;*.c;*.cpp;*.h;*.hpp;*.java;*.kt;*.rb;*.php;*.lua|" +
                     "Code Files (*.cs;*.py;*.js;*.ts;*.json;*.xml;*.html;*.css;*.sql;*.go;*.rs;*.cpp;*.java)|*.cs;*.py;*.js;*.jsx;*.ts;*.tsx;*.json;*.xml;*.xaml;*.html;*.htm;*.css;*.scss;*.sql;*.ps1;*.sh;*.yaml;*.yml;*.go;*.rs;*.c;*.cpp;*.h;*.hpp;*.java;*.kt|" +
                     "Markdown (*.md;*.markdown)|*.md;*.markdown|" +
                     "CSV / TSV (*.csv;*.tsv)|*.csv;*.tsv|" +
                     "Images (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.tif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.tif;*.tiff|" +
                     "All Files (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) == true)
        {
            foreach (string file in dialog.FileNames)
            {
                await OpenFileAsync(file);
            }
        }
    }

    public async Task OpenFileAsync(string filePath)
    {
        if (!File.Exists(filePath))
        {
            lbl_status_message.Text = $"File not found: {filePath}";
            return;
        }

        string fullPath = Path.GetFullPath(filePath);
        var existing = _tabs.FirstOrDefault(t => string.Equals(t.FilePath, fullPath, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            ActivateTab(existing);
            return;
        }

        using var span = ViewerTelemetry.StartSpan("MainWindow.OpenFile", Path.GetFileName(fullPath));

        try
        {
            lbl_status_message.Text = "Indexing & loading...";
            FileKind kind = _fileTypeDetector.Detect(fullPath);

            UserControl viewerControl;
            IDisposable? source = null;

            switch (kind)
            {
                case FileKind.Image:
                {
                    var imgViewer = new ImageViewerControl();
                    var bmp = _imageCache.LoadImage(fullPath);
                    imgViewer.LoadImage(bmp, _clipboardService);
                    viewerControl = imgViewer;
                    break;
                }
                case FileKind.Csv:
                {
                    var textSource = await PagedTextFileSource.OpenAsync(fullPath);
                    var csvSource = new VirtualizedCsvSource(textSource, _csvParser);
                    source = csvSource;
                    var csvViewer = new CsvViewerControl();
                    csvViewer.LoadSource(csvSource, _csvParser, _clipboardService, _appDataStore);
                    viewerControl = csvViewer;
                    break;
                }
                case FileKind.Markdown:
                {
                    var textSource = await PagedTextFileSource.OpenAsync(fullPath);
                    source = textSource;
                    var mdViewer = new MarkdownViewerControl();
                    await mdViewer.LoadSourceAsync(textSource, _markdownParser, _clipboardService, _appDataStore);
                    viewerControl = mdViewer;
                    break;
                }
                case FileKind.Code:
                {
                    var textSource = await PagedTextFileSource.OpenAsync(fullPath);
                    source = textSource;
                    var codeViewer = new TextFileViewerControl();
                    codeViewer.LoadSource(textSource, _clipboardService, syntaxHighlighter: _syntaxHighlighter, autoDetectSyntax: true);
                    viewerControl = codeViewer;
                    break;
                }
                default:
                {
                    var textSource = await PagedTextFileSource.OpenAsync(fullPath);
                    source = textSource;
                    var textViewer = new TextFileViewerControl();
                    textViewer.LoadSource(textSource, _clipboardService, syntaxHighlighter: _syntaxHighlighter, autoDetectSyntax: false);
                    viewerControl = textViewer;
                    break;
                }
            }

            var tab = new DocumentTab
            {
                FilePath = fullPath,
                Kind = kind,
                ViewerControl = viewerControl,
                Source = source
            };

            if (viewerControl is IDocumentViewerControl docViewer)
            {
                docViewer.ClickToCopyEnabled = btn_click_to_copy.IsChecked == true;
                docViewer.StatusChanged += (_, msg) =>
                {
                    tab.LastStatus = msg;
                    if (!_showingHome && _activeTab == tab)
                    {
                        lbl_status_message.Text = msg;
                    }
                };
            }

            _tabs.Add(tab);
            _appDataStore.RecordRecentDocument(fullPath, kind);
            ctrl_doc_center.Refresh();
            ActivateTab(tab);
        }
        catch (Exception ex)
        {
            lbl_status_message.Text = $"Error: {ex.Message}";
            MessageBox.Show(this, ex.Message, "Failed to Open File", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ActivateTab(DocumentTab tab)
    {
        _activeTab = tab;
        _showingHome = false;

        ctrl_doc_center.Visibility = Visibility.Collapsed;
        grid_tab_content.Children.Clear();
        grid_tab_content.Children.Add(tab.ViewerControl);
        grid_tab_content.Visibility = Visibility.Visible;

        lbl_file_kind.Text = tab.Kind.ToString().ToUpperInvariant();
        badge_file_kind.Visibility = Visibility.Visible;
        lbl_file_path.Text = tab.FilePath;
        lbl_status_message.Text = tab.LastStatus;
        Title = $"Tiny File Viewer — {Path.GetFileName(tab.FilePath)}";

        RenderTabStrip();
    }

    private void ShowHome()
    {
        _showingHome = true;
        grid_tab_content.Visibility = Visibility.Collapsed;
        ctrl_doc_center.Refresh();
        ctrl_doc_center.Visibility = Visibility.Visible;

        badge_file_kind.Visibility = Visibility.Collapsed;
        lbl_file_path.Text = "Document Center";
        lbl_status_message.Text = _tabs.Count == 0 ? "Ready" : $"{_tabs.Count} open tab(s)";
        Title = "Tiny File Viewer — Document Center";

        RenderTabStrip();
    }

    private void CloseTab(DocumentTab tab)
    {
        int index = _tabs.IndexOf(tab);
        if (index < 0) return;

        _tabs.RemoveAt(index);
        if (_activeTab == tab)
        {
            grid_tab_content.Children.Clear();
        }
        tab.Source?.Dispose();

        if (_tabs.Count == 0)
        {
            _activeTab = null;
            ShowHome();
            return;
        }

        if (_activeTab == tab)
        {
            int nextIndex = Math.Min(index, _tabs.Count - 1);
            ActivateTab(_tabs[nextIndex]);
        }
        else
        {
            RenderTabStrip();
        }
    }

    private void RenderTabStrip()
    {
        sp_document_tabs.Children.Clear();
        border_tab_strip.Visibility = _tabs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_tabs.Count == 0) return;

        var homeBtn = new Button
        {
            Content = "Home",
            Style = (Style)FindResource(_showingHome ? "sc_btn_primary" : "sc_btn"),
            Padding = new Thickness(10, 4, 10, 4),
            Margin = new Thickness(0, 0, 6, 0)
        };
        homeBtn.Click += (_, _) => ShowHome();
        sp_document_tabs.Children.Add(homeBtn);

        foreach (var tab in _tabs)
        {
            bool isActive = !_showingHome && _activeTab == tab;

            var pill = new Border
            {
                CornerRadius = new CornerRadius(5),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 6, 0),
                Padding = new Thickness(8, 3, 4, 3),
                ToolTip = tab.FilePath
            };
            pill.SetResourceReference(Border.BackgroundProperty, isActive ? "BgSelectedBrush" : "BgElevatedBrush");
            pill.SetResourceReference(Border.BorderBrushProperty, isActive ? "AccentBrush" : "BorderSubtleBrush");

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            var titleBtn = new Button
            {
                Content = Path.GetFileName(tab.FilePath),
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(2, 1, 2, 1),
                FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            titleBtn.SetResourceReference(Control.ForegroundProperty, "TextPrimaryBrush");
            titleBtn.Click += (_, _) => ActivateTab(tab);

            var pinBtn = new Button
            {
                Content = "Pin",
                Style = (Style)FindResource("sc_btn"),
                Padding = new Thickness(5, 1, 5, 1),
                FontSize = 10,
                Margin = new Thickness(4, 0, 0, 0),
                ToolTip = "Pin to active Document Center group"
            };
            pinBtn.Click += (_, _) =>
            {
                string? groupId = ctrl_doc_center.ActiveGroupId ?? _appDataStore.GetActiveWorkspace().PinnedGroups.FirstOrDefault()?.Id;
                if (groupId is not null)
                {
                    _appDataStore.PinFileToGroup(groupId, tab.FilePath);
                    ctrl_doc_center.Refresh();
                    lbl_status_message.Text = $"Pinned {Path.GetFileName(tab.FilePath)}";
                }
            };

            var closeBtn = new Button
            {
                Content = "×",
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(2, 0, 0, 0),
                FontWeight = FontWeights.Bold,
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Close tab"
            };
            closeBtn.SetResourceReference(Control.ForegroundProperty, "TextSecondaryBrush");
            closeBtn.Click += (_, _) => CloseTab(tab);

            row.Children.Add(titleBtn);
            row.Children.Add(pinBtn);
            row.Children.Add(closeBtn);
            pill.Child = row;
            sp_document_tabs.Children.Add(pill);
        }
    }

    private void OnHomeClick(object sender, RoutedEventArgs e) => ShowHome();

    private void OnClickToCopyToggled(object sender, RoutedEventArgs e)
    {
        bool enabled = btn_click_to_copy.IsChecked == true;
        btn_click_to_copy.Content = enabled ? "Click to Copy: ON" : "Click to Copy: OFF";

        foreach (var tab in _tabs)
        {
            if (tab.ViewerControl is IDocumentViewerControl viewer)
            {
                viewer.ClickToCopyEnabled = enabled;
            }
        }

        lbl_status_message.Text = enabled
            ? "Click to Copy ON: click any cell/row, image, or section to copy"
            : "Click to Copy OFF";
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
                RefreshAllTabThemes();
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
                InitializeThemes();
                RefreshAllTabThemes();
                lbl_status_message.Text = $"Loaded custom theme '{info.DisplayName}'";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Invalid Theme File", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private void RefreshAllTabThemes()
    {
        foreach (var tab in _tabs)
        {
            if (tab.ViewerControl is IDocumentViewerControl viewer)
            {
                viewer.RefreshTheme();
            }
        }
        ctrl_doc_center.Refresh();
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
            foreach (string file in files)
            {
                await OpenFileAsync(file);
            }
        }
    }
}
