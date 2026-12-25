using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Application.Telemetry;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Files;
using TinyFileViewer.Infrastructure.ImageProcessing;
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
        public required string FilePath { get; set; }
        public required FileKind Kind { get; init; }
        public required UserControl ViewerControl { get; init; }
        public IDisposable? Source { get; set; }
        public string LastStatus { get; set; } = "Ready";
        public bool IsEditMode { get; set; }
        public bool HasUnsavedChanges { get; set; }
        public bool IsCompare { get; init; }
        public string? DisplayTitle { get; set; }
    }

    private readonly IFileTypeDetector _fileTypeDetector = new FileTypeDetector();
    private readonly IFileCompareService _fileCompareService = new FileCompareService();
    private readonly ICsvParser _csvParser = new Rfc4180CsvParser();
    private readonly IXlsxWorkbookReader _xlsxReader = new XlsxWorkbookReader();
    private readonly IDocxDocumentReader _docxReader = new DocxDocumentReader();
    private readonly ISqliteDatabaseReader _sqliteReader = new SqliteDatabaseReader();
    private readonly IMarkdownParser _markdownParser = new SimpleMarkdownParser();
    private readonly ISyntaxHighlighter _syntaxHighlighter = new CodeSyntaxHighlighter();
    private readonly ITextDocumentService _textDocumentService = new TextDocumentService();
    private readonly IImageOperationRegistry _imageOperationRegistry = new ImageOperationRegistry();
    private readonly IImageCodecService _imageCodecService = new WpfImageCodecService();
    private readonly WpfClipboardService _clipboardService = new();
    private readonly ImageCacheService _imageCache = new(16);
    private readonly IThemeManager _themeManager = new ThemeManager();
    private readonly IAppDataStore _appDataStore = new JsonAppDataStore();
    private readonly TextSyncCoordinator _textSyncCoordinator = new();

    private readonly DualSectionTabStore<DocumentTab> _sections = new();
    private readonly List<DocumentTab> _tabs = [];
    private DocumentTab? _activeTab;
    private SectionCompareMatch? _currentAutoCompareMatch;
    private FileCompareControl? _inlineAutoCompareControl;
    private int _autoCompareVersion;
    private bool _showingHome = true;
    private bool _isUpdatingCombos;
    private bool _bypassClosePrompt;
    private DispatcherTimer? _toastTimer;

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
        if (tab.ViewerControl is IDisposable disposableViewer && !ReferenceEquals(disposableViewer, tab.Source))
        {
            disposableViewer.Dispose();
        }
            }
            _tabs.Clear();
            _sections.ClearAll();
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
        ctrl_workspace_picker.ActiveWorkspaceChanged += (_, _) =>
        {
            ctrl_doc_center.OnWorkspaceChanged();
            RenderTabStrip();
        };
        ctrl_workspace_picker.StatusChanged += (_, msg) => lbl_status_message.Text = msg;
    }

    private void InitializeDocumentCenter()
    {
        ctrl_doc_center.Initialize(_appDataStore, _fileTypeDetector);
        ctrl_doc_center.OpenFileRequested += async (_, e) => await OpenFileAsync(e.FilePath, e.ActivateTab);
        ctrl_doc_center.OpenMultipleFilesRequested += async (_, paths) =>
        {
            foreach (string path in paths)
            {
                await OpenFileAsync(path);
            }
        };
        ctrl_doc_center.CompareFilesRequested += (_, pair) => OpenCompareTab(pair.LeftPath, pair.RightPath);
        ctrl_doc_center.RenameFilesRequested += async (_, paths) => await RenameFilesAsync(paths);
        ctrl_doc_center.StatusChanged += (_, msg) => lbl_status_message.Text = msg;
        ctrl_doc_center.PinnedFilesChanged += (_, _) => RenderTabStrip();
    }

    private async void OnOpenFileClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open File(s)",
            Multiselect = true,
            Filter = "All Supported|*.md;*.markdown;*.csv;*.tsv;*.xlsx;*.docx;*.pdf;*.db;*.sqlite;*.sqlite3;*.db3;*.s3db;*.html;*.htm;*.xhtml;*.shtml;*.svg;*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.tif;*.tiff;*.txt;*.log;*.json;*.xml;*.xaml;*.csproj;*.cs;*.py;*.js;*.jsx;*.ts;*.tsx;*.css;*.scss;*.yaml;*.yml;*.ini;*.cfg;*.toml;*.sql;*.ps1;*.sh;*.go;*.rs;*.c;*.cpp;*.h;*.hpp;*.java;*.kt;*.rb;*.php;*.lua|" +
                     "Documents (*.docx;*.pdf;*.html;*.htm;*.xhtml;*.shtml;*.svg;*.md;*.markdown)|*.docx;*.pdf;*.html;*.htm;*.xhtml;*.shtml;*.svg;*.md;*.markdown|" +
                     "Code Files (*.cs;*.py;*.js;*.ts;*.json;*.xml;*.css;*.sql;*.go;*.rs;*.cpp;*.java)|*.cs;*.py;*.js;*.jsx;*.ts;*.tsx;*.json;*.xml;*.xaml;*.css;*.scss;*.sql;*.ps1;*.sh;*.yaml;*.yml;*.go;*.rs;*.c;*.cpp;*.h;*.hpp;*.java;*.kt|" +
                     "Markdown (*.md;*.markdown)|*.md;*.markdown|" +
                     "CSV / TSV (*.csv;*.tsv)|*.csv;*.tsv|" +
                     "Excel Workbook (*.xlsx)|*.xlsx|" +
                     "SQLite Database (*.db;*.sqlite;*.sqlite3;*.db3;*.s3db)|*.db;*.sqlite;*.sqlite3;*.db3;*.s3db|" +
                     "Word Document (*.docx)|*.docx|" +
                     "PDF Document (*.pdf)|*.pdf|" +
                     "HTML Document (*.html;*.htm;*.xhtml;*.shtml;*.svg)|*.html;*.htm;*.xhtml;*.shtml;*.svg|" +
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

    private void OnCompareFilesClick(object sender, RoutedEventArgs e)
    {
        string? left = !_showingHome && _activeTab is { IsCompare: false } ? _activeTab.FilePath : null;
        string? right = null;
        if (left is not null)
        {
            right = _tabs.FirstOrDefault(t => !t.IsCompare && !string.Equals(t.FilePath, left, StringComparison.OrdinalIgnoreCase))?.FilePath;
        }
        OpenCompareTab(left, right);
    }

    public void OpenCompareTab(string? leftPath = null, string? rightPath = null)
    {
        var available = _tabs
            .Where(t => !t.IsCompare && !string.IsNullOrWhiteSpace(t.FilePath))
            .Select(t => t.FilePath)
            .Concat(_appDataStore.State.RecentDocuments.Select(r => r.FilePath))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var compareCtrl = new FileCompareControl();
        compareCtrl.ClickToCopyEnabled = btn_click_to_copy.IsChecked == true;
        compareCtrl.Initialize(_fileCompareService, _fileTypeDetector, _clipboardService, available, leftPath, rightPath);

        string title = BuildCompareTitle(leftPath, rightPath);
        var tab = new DocumentTab
        {
            FilePath = string.Empty,
            Kind = FileKind.Unknown,
            ViewerControl = compareCtrl,
            IsCompare = true,
            DisplayTitle = title,
            LastStatus = leftPath is not null && rightPath is not null
                ? $"Comparing {Path.GetFileName(leftPath)} vs {Path.GetFileName(rightPath)}"
                : "Select two files to compare"
        };

        compareCtrl.StatusChanged += (_, msg) =>
        {
            tab.LastStatus = msg;
            tab.DisplayTitle = BuildCompareTitle(compareCtrl.LeftPath, compareCtrl.RightPath);
            if (!_showingHome && _activeTab == tab)
            {
                lbl_status_message.Text = msg;
                lbl_file_path.Text = string.IsNullOrWhiteSpace(compareCtrl.LeftPath) && string.IsNullOrWhiteSpace(compareCtrl.RightPath)
                    ? "Compare Mode"
                    : $"{compareCtrl.LeftPath ?? "?"}  ⇄  {compareCtrl.RightPath ?? "?"}";
                UpdateWindowTitleForTab(tab);
            }
            RenderTabStrip();
        };

        _tabs.Add(tab);
        _sections.AddTab(_sections.IsDualMode ? _sections.FocusedSection : SectionId.Primary, tab, activate: true);
        ActivateTab(tab);
    }

    private static string BuildCompareTitle(string? leftPath, string? rightPath)
    {
        if (!string.IsNullOrWhiteSpace(leftPath) && !string.IsNullOrWhiteSpace(rightPath))
        {
            return $"Compare: {Path.GetFileName(leftPath)} ↔ {Path.GetFileName(rightPath)}";
        }
        if (!string.IsNullOrWhiteSpace(leftPath))
        {
            return $"Compare: {Path.GetFileName(leftPath)} ↔ ...";
        }
        return "Compare Files";
    }

    private void OpenCompareGroupFromTab(DocumentTab targetTab, CompareGroupMode mode)
    {
        var openPaths = _tabs
            .Where(t => !t.IsCompare && !string.IsNullOrWhiteSpace(t.FilePath))
            .Select(t => t.FilePath)
            .ToList();

        var selected = CompareTargetSelector.SelectFiles(openPaths, targetTab.FilePath, mode, _fileTypeDetector);
        string modeLabel = CompareTargetSelector.GetModeDisplayName(mode, targetTab.FilePath, _fileTypeDetector);

        if (selected.Count < 2)
        {
            lbl_status_message.Text = $"Need at least 2 open files for Compare All ({modeLabel})";
            return;
        }

        OpenMultiCompareTab(selected, targetTab.FilePath, modeLabel);
    }

    public void OpenMultiCompareTab(IReadOnlyList<string> filePaths, string baselinePath, string modeLabel)
    {
        var ordered = MultiFileCompareService.OrderWithBaselineFirst(baselinePath, filePaths);
        if (ordered.Count < 2)
        {
            lbl_status_message.Text = "Need at least 2 files to compare";
            return;
        }

        var multiCtrl = new MultiFileCompareControl();
        multiCtrl.ClickToCopyEnabled = btn_click_to_copy.IsChecked == true;
        multiCtrl.Initialize(_fileCompareService, _fileTypeDetector, _clipboardService, ordered, ordered[0], modeLabel);

        string title = $"Compare {modeLabel} ({ordered.Count})";
        var tab = new DocumentTab
        {
            FilePath = string.Empty,
            Kind = FileKind.Unknown,
            ViewerControl = multiCtrl,
            IsCompare = true,
            DisplayTitle = title,
            LastStatus = $"Comparing {ordered.Count} files ({modeLabel})"
        };

        multiCtrl.StatusChanged += (_, msg) =>
        {
            tab.LastStatus = msg;
            if (!_showingHome && _activeTab == tab)
            {
                lbl_status_message.Text = msg;
                lbl_file_path.Text = $"Compare Mode ({multiCtrl.ModeLabel}) — {multiCtrl.FilePaths.Count} files";
                UpdateWindowTitleForTab(tab);
            }
        };

        multiCtrl.OpenPairCompareRequested += (_, pair) => OpenCompareTab(pair.LeftPath, pair.RightPath);

        _tabs.Add(tab);
        _sections.AddTab(_sections.IsDualMode ? _sections.FocusedSection : SectionId.Primary, tab, activate: true);
        ActivateTab(tab);
    }

    public Task OpenFileAsync(string filePath, bool activateTab = true) =>
        OpenFileAsync(filePath, activateTab, targetSection: null);

    public async Task OpenFileAsync(string filePath, bool activateTab, SectionId? targetSection)
    {
        if (!File.Exists(filePath))
        {
            lbl_status_message.Text = $"File not found: {filePath}";
            return;
        }

        string fullPath = Path.GetFullPath(filePath);
        SectionId section = _sections.IsDualMode
            ? (targetSection ?? _sections.FocusedSection)
            : SectionId.Primary;

        // In dual mode, deduplicate only within the target section so the same file can be
        // opened or compared across both sections when desired.
        var searchPool = _sections.IsDualMode ? _sections.GetTabs(section) : _tabs;
        var existing = searchPool.FirstOrDefault(t => !t.IsCompare && string.Equals(t.FilePath, fullPath, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            if (activateTab)
            {
                ActivateTab(existing);
            }
            else
            {
                lbl_status_message.Text = $"Already open in tab: {Path.GetFileName(fullPath)}";
            }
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
                    imgViewer.LoadImage(bmp, _clipboardService, fullPath, _imageOperationRegistry, _imageCodecService, _imageCache);
                    viewerControl = imgViewer;
                    break;
                }
                case FileKind.Csv:
                {
                    var textSource = await PagedTextFileSource.OpenAsync(fullPath);
                    var csvSource = new VirtualizedCsvSource(textSource, _csvParser);
                    source = csvSource;
                    var csvViewer = new CsvViewerControl();
                    csvViewer.LoadSource(csvSource, _csvParser, _clipboardService, _appDataStore, textSource, _textDocumentService);
                    viewerControl = csvViewer;
                    break;
                }
                case FileKind.Xlsx:
                {
                    var workbook = await _xlsxReader.ReadAsync(fullPath);
                    var xlsxViewer = new XlsxViewerControl();
                    xlsxViewer.LoadWorkbook(workbook, _clipboardService, _appDataStore);
                    viewerControl = xlsxViewer;
                    break;
                }
                case FileKind.Docx:
                {
                    var docx = await _docxReader.ReadAsync(fullPath);
                    var docxViewer = new DocxViewerControl();
                    docxViewer.LoadDocument(docx, _clipboardService);
                    viewerControl = docxViewer;
                    break;
                }
                case FileKind.Sqlite:
                {
                    var sqliteViewer = new SqliteViewerControl();
                    await sqliteViewer.LoadDatabaseAsync(fullPath, _sqliteReader, _clipboardService);
                    viewerControl = sqliteViewer;
                    break;
                }
                case FileKind.Html:
                {
                    var textSource = await PagedTextFileSource.OpenAsync(fullPath);
                    source = textSource;
                    var htmlViewer = new HtmlViewerControl();
                    await htmlViewer.LoadSourceAsync(textSource, _clipboardService, _syntaxHighlighter, _textDocumentService);
                    viewerControl = htmlViewer;
                    break;
                }
                case FileKind.Pdf:
                {
                    var pdfViewer = new PdfViewerControl();
                    await pdfViewer.LoadFileAsync(fullPath);
                    source = pdfViewer;
                    viewerControl = pdfViewer;
                    break;
                }
                case FileKind.Markdown:
                {
                    var textSource = await PagedTextFileSource.OpenAsync(fullPath);
                    source = textSource;
                    var mdViewer = new MarkdownViewerControl();
                    await mdViewer.LoadSourceAsync(textSource, _markdownParser, _clipboardService, _appDataStore, _textDocumentService);
                    viewerControl = mdViewer;
                    break;
                }
                case FileKind.Code:
                {
                    var textSource = await PagedTextFileSource.OpenAsync(fullPath);
                    source = textSource;
                    var codeViewer = new TextFileViewerControl();
                    codeViewer.LoadSource(
                        textSource,
                        _clipboardService,
                        syntaxHighlighter: _syntaxHighlighter,
                        autoDetectSyntax: true,
                        textDocumentService: _textDocumentService,
                        appDataStore: _appDataStore,
                        resolveAttentionSource: ResolveOpenAttentionSource);
                    codeViewer.AttentionConfigChanged += (_, fileNameKey) => RefreshAttentionLinesForFileName(fileNameKey);
                    viewerControl = codeViewer;
                    break;
                }
                default:
                {
                    var textSource = await PagedTextFileSource.OpenAsync(fullPath);
                    source = textSource;
                    var textViewer = new TextFileViewerControl();
                    textViewer.LoadSource(
                        textSource,
                        _clipboardService,
                        syntaxHighlighter: _syntaxHighlighter,
                        autoDetectSyntax: false,
                        textDocumentService: _textDocumentService,
                        appDataStore: _appDataStore,
                        resolveAttentionSource: ResolveOpenAttentionSource);
                    textViewer.AttentionConfigChanged += (_, fileNameKey) => RefreshAttentionLinesForFileName(fileNameKey);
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

            if (viewerControl is TextFileViewerControl textInfoViewer)
            {
                textInfoViewer.MaxLineInfoChanged += (_, info) =>
                {
                    if (!_showingHome && _activeTab == tab)
                    {
                        UpdateStatusMaxLineInfo(info);
                    }
                };
                textInfoViewer.CursorPositionChanged += (_, position) => OnTextTabCursorPositionChanged(tab, position);
            }

            if (viewerControl is IEditableDocumentControl editable)
            {
                editable.DirtyStateChanged += (_, dirty) =>
                {
                    tab.HasUnsavedChanges = dirty;
                    if (!_showingHome && _activeTab == tab)
                    {
                        UpdateWindowTitleForTab(tab);
                    }
                    RenderTabStrip();
                };

                editable.EditModeChanged += (_, editOn) =>
                {
                    tab.IsEditMode = editOn;
                    if (!_showingHome && _activeTab == tab)
                    {
                        SyncEditModeButton(tab);
                    }
                };

                editable.FileSaved += async (_, savedPath) => await OnTabFileSavedAsync(tab, savedPath);
            }

            _tabs.Add(tab);
            _sections.AddTab(section, tab, activateTab);
            _appDataStore.RecordRecentDocument(fullPath, kind);
            ctrl_doc_center.Refresh();
            if (activateTab)
            {
                ActivateTab(tab);
            }
            else
            {
                RenderTabStrip();
                lbl_status_message.Text = $"Opened in background: {Path.GetFileName(fullPath)}";
            }
        }
        catch (Exception ex)
        {
            lbl_status_message.Text = $"Error: {ex.Message}";
            MessageBox.Show(this, ex.Message, "Failed to Open File", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ActivateTab(DocumentTab tab)
    {
        var section = _sections.FindSectionOf(tab) ?? SectionId.Primary;
        _sections.SetActiveTab(section, tab);
        _sections.FocusedSection = section;

        _activeTab = tab;
        _showingHome = false;

        ctrl_doc_center.Visibility = Visibility.Collapsed;

        if (_sections.IsDualMode)
        {
            grid_tab_content.Children.Clear();
            grid_tab_content.Visibility = Visibility.Collapsed;
            grid_dual_container.Visibility = Visibility.Visible;
            SyncDualSectionContentHosts();
            UpdateSectionFocusBorders();
        }
        else
        {
            ClearDualSectionContentHosts();
            grid_dual_container.Visibility = Visibility.Collapsed;
            grid_tab_content.Children.Clear();
            grid_tab_content.Children.Add(tab.ViewerControl);
            grid_tab_content.Visibility = Visibility.Visible;
        }

        UpdateHeaderForFocusedTab(tab);

        if (_textSyncCoordinator.IsEnabled &&
            _textSyncCoordinator.LastPosition is { } lastPos &&
            tab.ViewerControl is TextFileViewerControl syncedViewer)
        {
            Dispatcher.BeginInvoke(
                DispatcherPriority.Loaded,
                () =>
                {
                    if (_activeTab == tab && _textSyncCoordinator.IsEnabled)
                    {
                        syncedViewer.ApplySyncedCursorPosition(lastPos, scrollIntoView: true);
                    }
                });
        }

        RenderTabStrip();

        if (_sections.IsDualMode)
        {
            _ = EvaluateAutoCompareAsync();
        }
    }

    private void UpdateHeaderForFocusedTab(DocumentTab tab)
    {
        lbl_file_kind.Text = tab.IsCompare ? "COMPARE" : tab.Kind.ToString().ToUpperInvariant();
        badge_file_kind.Visibility = Visibility.Visible;
        if (tab.IsCompare && tab.ViewerControl is FileCompareControl cmp)
        {
            cmp.UpdateAvailableFiles(_tabs
                .Where(t => !t.IsCompare && !string.IsNullOrWhiteSpace(t.FilePath))
                .Select(t => t.FilePath)
                .Concat(_appDataStore.State.RecentDocuments.Select(r => r.FilePath)));
            lbl_file_path.Text = string.IsNullOrWhiteSpace(cmp.LeftPath) && string.IsNullOrWhiteSpace(cmp.RightPath)
                ? "Compare Mode"
                : $"{cmp.LeftPath ?? "?"}  ⇄  {cmp.RightPath ?? "?"}";
        }
        else if (tab.IsCompare && tab.ViewerControl is MultiFileCompareControl multiCmp)
        {
            lbl_file_path.Text = $"Compare Mode ({multiCmp.ModeLabel}) — {multiCmp.FilePaths.Count} files";
        }
        else
        {
            lbl_file_path.Text = tab.FilePath;
        }
        lbl_status_message.Text = tab.LastStatus;
        UpdateStatusMaxLineInfo(tab.ViewerControl is TextFileViewerControl tv ? tv.MaxLineInfo : null);
        UpdateWindowTitleForTab(tab);
        SyncEditModeButton(tab);
    }

    private void UpdateWindowTitleForTab(DocumentTab tab)
    {
        if (tab.IsCompare)
        {
            Title = $"Tiny File Viewer — {tab.DisplayTitle ?? "Compare Files"}";
            return;
        }
        string dirty = tab.HasUnsavedChanges ? "* " : string.Empty;
        Title = $"Tiny File Viewer — {dirty}{Path.GetFileName(tab.FilePath)}";
    }

    private void SyncEditModeButton(DocumentTab? tab)
    {
        bool canEdit = !_showingHome && tab?.ViewerControl is IEditableDocumentControl;
        btn_edit_mode.IsEnabled = canEdit;
        bool isOn = canEdit && tab!.IsEditMode;
        btn_edit_mode.IsChecked = isOn;
        btn_edit_mode.Content = isOn ? "Edit Mode: ON" : "Edit Mode: OFF";
    }

    private async Task OnTabFileSavedAsync(DocumentTab tab, string savedPath)
    {
        string fullSaved = Path.GetFullPath(savedPath);
        tab.FilePath = fullSaved;

        if (tab.Kind == FileKind.Image)
        {
            _imageCache.Invalidate(fullSaved);
        }
        else if (tab.ViewerControl is TextFileViewerControl textViewer)
        {
            var newSource = await PagedTextFileSource.OpenAsync(fullSaved);
            tab.Source?.Dispose();
            tab.Source = newSource;
            textViewer.RefreshViewSource(newSource);
            RefreshAttentionLinesForFileName(TextAttentionService.GetFileNameKey(fullSaved));
        }
        else if (tab.ViewerControl is MarkdownViewerControl mdViewer)
        {
            var newSource = await PagedTextFileSource.OpenAsync(fullSaved);
            tab.Source?.Dispose();
            tab.Source = newSource;
            await mdViewer.RefreshViewSourceAsync(newSource);
        }
        else if (tab.ViewerControl is HtmlViewerControl htmlViewer)
        {
            var newSource = await PagedTextFileSource.OpenAsync(fullSaved);
            tab.Source?.Dispose();
            tab.Source = newSource;
            await htmlViewer.RefreshViewSourceAsync(newSource);
        }
        else if (tab.ViewerControl is CsvViewerControl csvViewer)
        {
            var newTextSource = await PagedTextFileSource.OpenAsync(fullSaved);
            var newCsvSource = new VirtualizedCsvSource(newTextSource, _csvParser);
            tab.Source?.Dispose();
            tab.Source = newCsvSource;
            csvViewer.RefreshViewSource(newCsvSource, newTextSource);
        }

        _appDataStore.RecordRecentDocument(fullSaved, tab.Kind);
        ctrl_doc_center.Refresh();

        if (tab.ViewerControl is IEditableDocumentControl editable && editable.IsEditMode)
        {
            await editable.SetEditModeAsync(false);
            if (!_showingHome && _activeTab == tab)
            {
                SyncEditModeButton(tab);
            }
        }

        string savedFileName = Path.GetFileName(fullSaved);
        if (!_showingHome && _activeTab == tab)
        {
            lbl_file_path.Text = fullSaved;
            lbl_status_message.Text = $"Saved {savedFileName} — Read-Only mode";
            UpdateWindowTitleForTab(tab);
        }

        ShowToastNotification("File Saved", $"Saved '{savedFileName}' and switched to Read-Only mode.");
        RenderTabStrip();
        if (_sections.IsDualMode)
        {
            _ = EvaluateAutoCompareAsync();
        }
    }

    private async Task RenameFilesAsync(IReadOnlyList<string> filePaths)
    {
        var distinct = filePaths
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (distinct.Count == 0) return;

        if (distinct.Count == 1)
        {
            string oldPath = distinct[0];
            if (!File.Exists(oldPath))
            {
                lbl_status_message.Text = $"File not found: {oldPath}";
                MessageBox.Show(this, $"File not found:\n{oldPath}", "Rename File", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var dialog = new FileRenameDialog(oldPath) { Owner = this };
            if (dialog.ShowDialog() != true || string.IsNullOrWhiteSpace(dialog.SingleNewFileName))
            {
                return;
            }

            var result = await ExecuteRenameWithOpenTabHandlingAsync(oldPath, dialog.SingleNewFileName);
            if (!result.Success)
            {
                lbl_status_message.Text = $"Rename failed: {result.ErrorMessage}";
                MessageBox.Show(this, result.ErrorMessage ?? "Unknown error", "Rename Failed", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            string oldName = Path.GetFileName(result.OldPath);
            string newName = Path.GetFileName(result.NewPath);
            ctrl_doc_center.Refresh();
            RenderTabStrip();
            lbl_status_message.Text = $"Renamed '{oldName}' → '{newName}'";
            ShowToastNotification("File Renamed", $"'{oldName}' → '{newName}'");
            return;
        }

        // Batch rename mode (2+ files)
        var batchDialog = new FileRenameDialog(distinct) { Owner = this };
        if (batchDialog.ShowDialog() != true || batchDialog.BatchItemsToRename.Count == 0)
        {
            return;
        }

        int successCount = 0;
        var failures = new List<string>();
        foreach (var item in batchDialog.BatchItemsToRename)
        {
            var result = await ExecuteRenameWithOpenTabHandlingAsync(item.OldPath, item.NewFileName);
            if (result.Success)
            {
                successCount++;
            }
            else
            {
                failures.Add($"{item.OldFileName}: {result.ErrorMessage}");
            }
        }

        ctrl_doc_center.Refresh();
        RenderTabStrip();

        if (failures.Count == 0)
        {
            lbl_status_message.Text = $"Renamed {successCount} file(s)";
            ShowToastNotification("Batch Rename Complete", $"Renamed {successCount} file(s) on disk.");
        }
        else
        {
            lbl_status_message.Text = $"Renamed {successCount} file(s), {failures.Count} failed";
            MessageBox.Show(
                this,
                $"Renamed {successCount} file(s).\n\nFailed:\n" + string.Join("\n", failures.Take(10)),
                "Batch Rename Completed with Errors",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private async Task<FileRenameResult> ExecuteRenameWithOpenTabHandlingAsync(string oldPath, string newFileName)
    {
        string fullOld = Path.GetFullPath(oldPath);
        var openTab = _tabs.FirstOrDefault(t =>
            !t.IsCompare && string.Equals(t.FilePath, fullOld, StringComparison.OrdinalIgnoreCase));

        if (openTab is not null && openTab.ViewerControl is IEditableDocumentControl editable && editable.HasUnsavedChanges)
        {
            ActivateTab(openTab);
            if (!await editable.ConfirmDiscardOrSaveAsync())
            {
                return new FileRenameResult(false, fullOld, string.Empty, "Rename cancelled due to unsaved changes.");
            }
        }

        if (openTab?.ViewerControl is PdfViewerControl pdfBefore)
        {
            pdfBefore.PrepareForRename();
        }

        var result = FileRenameService.RenameOnDisk(fullOld, newFileName);
        if (!result.Success)
        {
            // Restore PDF preview if rename failed
            if (openTab?.ViewerControl is PdfViewerControl pdfRestore)
            {
                await pdfRestore.LoadFileAsync(fullOld);
            }
            return result;
        }

        _appDataStore.UpdateFilePath(result.OldPath, result.NewPath);

        if (openTab is not null)
        {
            await RebindOpenTabAfterRenameAsync(openTab, result.OldPath, result.NewPath);
        }

        return result;
    }

    private async Task RebindOpenTabAfterRenameAsync(DocumentTab tab, string oldPath, string newPath)
    {
        string fullNew = Path.GetFullPath(newPath);
        tab.FilePath = fullNew;

        try
        {
            if (tab.Kind == FileKind.Image)
            {
                _imageCache.Invalidate(oldPath);
                _imageCache.Invalidate(fullNew);
                if (tab.ViewerControl is ImageViewerControl imgViewer)
                {
                    imgViewer.UpdateFilePath(fullNew);
                }
            }
            else if (tab.ViewerControl is TextFileViewerControl textViewer)
            {
                var newSource = await PagedTextFileSource.OpenAsync(fullNew);
                tab.Source?.Dispose();
                tab.Source = newSource;
                textViewer.RefreshViewSource(newSource);
                RefreshAttentionLinesForFileName(TextAttentionService.GetFileNameKey(fullNew));
            }
            else if (tab.ViewerControl is MarkdownViewerControl mdViewer)
            {
                var newSource = await PagedTextFileSource.OpenAsync(fullNew);
                tab.Source?.Dispose();
                tab.Source = newSource;
                await mdViewer.RefreshViewSourceAsync(newSource);
            }
            else if (tab.ViewerControl is HtmlViewerControl htmlViewer)
            {
                var newSource = await PagedTextFileSource.OpenAsync(fullNew);
                tab.Source?.Dispose();
                tab.Source = newSource;
                await htmlViewer.RefreshViewSourceAsync(newSource);
            }
            else if (tab.ViewerControl is CsvViewerControl csvViewer)
            {
                var newTextSource = await PagedTextFileSource.OpenAsync(fullNew);
                var newCsvSource = new VirtualizedCsvSource(newTextSource, _csvParser);
                tab.Source?.Dispose();
                tab.Source = newCsvSource;
                csvViewer.RefreshViewSource(newCsvSource, newTextSource);
            }
            else if (tab.ViewerControl is PdfViewerControl pdfViewer)
            {
                await pdfViewer.LoadFileAsync(fullNew);
            }
            else if (tab.ViewerControl is SqliteViewerControl sqliteViewer)
            {
                await sqliteViewer.LoadDatabaseAsync(fullNew, _sqliteReader, _clipboardService);
            }
            else if (tab.ViewerControl is XlsxViewerControl xlsxViewer)
            {
                xlsxViewer.UpdateFilePath(fullNew);
            }
        }
        catch (Exception ex)
        {
            tab.LastStatus = $"Renamed to {Path.GetFileName(fullNew)} (refresh warning: {ex.Message})";
        }

        if (!_showingHome && _activeTab == tab)
        {
            lbl_file_path.Text = fullNew;
            UpdateWindowTitleForTab(tab);
        }
        if (_sections.IsDualMode)
        {
            _ = EvaluateAutoCompareAsync();
        }
    }

    private void ShowToastNotification(string title, string message, int durationSeconds = 3)
    {
        lbl_toast_title.Text = title;
        lbl_toast_message.Text = message;
        toast_notification.Visibility = Visibility.Visible;

        _toastTimer?.Stop();
        _toastTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(durationSeconds)
        };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer?.Stop();
            toast_notification.Visibility = Visibility.Collapsed;
        };
        _toastTimer.Start();
    }

    private void OnToastCloseClick(object sender, RoutedEventArgs e)
    {
        _toastTimer?.Stop();
        toast_notification.Visibility = Visibility.Collapsed;
    }

    private void ShowHome()
    {
        _showingHome = true;
        grid_tab_content.Visibility = Visibility.Collapsed;
        grid_dual_container.Visibility = Visibility.Collapsed;
        HideAutoCompareInlineDiff();
        ctrl_doc_center.Refresh();
        ctrl_doc_center.Visibility = Visibility.Visible;

        badge_file_kind.Visibility = Visibility.Collapsed;
        lbl_file_path.Text = "Document Center";
        lbl_status_message.Text = _tabs.Count == 0 ? "Ready" : $"{_tabs.Count} open tab(s)";
        UpdateStatusMaxLineInfo(null);
        Title = "Tiny File Viewer — Document Center";
        SyncEditModeButton(null);

        RenderTabStrip();
    }

    private async Task CloseTabAsync(DocumentTab tab)
    {
        if (tab.ViewerControl is IEditableDocumentControl editable && editable.HasUnsavedChanges)
        {
            ActivateTab(tab);
            if (!await editable.ConfirmDiscardOrSaveAsync())
            {
                return;
            }
        }

        int index = _tabs.IndexOf(tab);
        if (index < 0) return;

        bool wasActiveFocused = _activeTab == tab;
        _tabs.RemoveAt(index);
        _sections.RemoveTab(tab, out var closedSection, out var sectionNextActive);

        grid_tab_content.Children.Remove(tab.ViewerControl);
        grid_section1_content.Children.Remove(tab.ViewerControl);
        grid_section2_content.Children.Remove(tab.ViewerControl);

        tab.Source?.Dispose();
        if (tab.ViewerControl is IDisposable disposableViewer && !ReferenceEquals(disposableViewer, tab.Source))
        {
            disposableViewer.Dispose();
        }

        if (_tabs.Count == 0)
        {
            _activeTab = null;
            ShowHome();
            return;
        }

        if (_sections.IsDualMode)
        {
            if (wasActiveFocused)
            {
                DocumentTab? fallback = sectionNextActive
                    ?? _sections.GetActiveTab(closedSection == SectionId.Primary ? SectionId.Secondary : SectionId.Primary);
                if (fallback is not null)
                {
                    ActivateTab(fallback);
                    return;
                }
            }

            SyncDualSectionContentHosts();
            UpdateSectionFocusBorders();
            RenderTabStrip();
            _ = EvaluateAutoCompareAsync();
            return;
        }

        if (wasActiveFocused)
        {
            int nextIndex = Math.Min(index, _tabs.Count - 1);
            ActivateTab(_tabs[nextIndex]);
        }
        else
        {
            RenderTabStrip();
        }
    }

    private async Task CloseAllTabsAsync()
    {
        if (_tabs.Count == 0) return;

        foreach (var tab in _tabs.ToList())
        {
            if (tab.ViewerControl is IEditableDocumentControl editable && editable.HasUnsavedChanges)
            {
                ActivateTab(tab);
                if (!await editable.ConfirmDiscardOrSaveAsync())
                {
                    RenderTabStrip();
                    return;
                }
            }

            _tabs.Remove(tab);
            _sections.RemoveTab(tab, out _, out _);
            grid_tab_content.Children.Remove(tab.ViewerControl);
            grid_section1_content.Children.Remove(tab.ViewerControl);
            grid_section2_content.Children.Remove(tab.ViewerControl);
            if (_activeTab == tab)
            {
                _activeTab = null;
            }
            tab.Source?.Dispose();
            if (tab.ViewerControl is IDisposable disposableViewer && !ReferenceEquals(disposableViewer, tab.Source))
            {
                disposableViewer.Dispose();
            }
        }

        ShowHome();
    }

    private void RenderTabStrip()
    {
        if (_sections.IsDualMode && !_showingHome)
        {
            border_tab_strip.Visibility = Visibility.Collapsed;
            RenderSectionTabList(sp_section1_tabs, SectionId.Primary);
            RenderSectionTabList(sp_section2_tabs, SectionId.Secondary);
            return;
        }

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
            sp_document_tabs.Children.Add(BuildTabPill(tab, isActive, section: null));
        }
    }

    private void RenderSectionTabList(StackPanel targetPanel, SectionId section)
    {
        targetPanel.Children.Clear();
        var sectionTabs = _sections.GetTabs(section);
        var sectionActive = _sections.GetActiveTab(section);
        foreach (var tab in sectionTabs)
        {
            bool isActive = sectionActive == tab;
            targetPanel.Children.Add(BuildTabPill(tab, isActive, section));
        }
    }

    private Border BuildTabPill(DocumentTab tab, bool isActive, SectionId? section)
    {
        string? highlightHex = tab.IsCompare || string.IsNullOrWhiteSpace(tab.FilePath)
            ? null
            : _appDataStore.GetFileHighlightColor(tab.FilePath, ctrl_doc_center.ActiveGroupId);
        Color? highlightColor = HighlightBrushHelper.TryParseHexColor(highlightHex);

        var pill = new Border
        {
            CornerRadius = new CornerRadius(5),
            Margin = new Thickness(0, 0, 6, 0),
            Padding = new Thickness(8, 3, 4, 3),
            ToolTip = tab.IsCompare ? (tab.DisplayTitle ?? "Compare Files") : tab.FilePath
        };
        HighlightBrushHelper.ApplyTabHighlightBorder(pill, highlightColor, isActive);

        if (!tab.IsCompare)
        {
            var openPaths = _tabs
                .Where(t => !t.IsCompare && !string.IsNullOrWhiteSpace(t.FilePath))
                .Select(t => t.FilePath)
                .ToList();
            var allMatches = CompareTargetSelector.SelectFiles(openPaths, tab.FilePath, CompareGroupMode.All, _fileTypeDetector);
            var sameTypeMatches = CompareTargetSelector.SelectFiles(openPaths, tab.FilePath, CompareGroupMode.SameType, _fileTypeDetector);
            var sameNameMatches = CompareTargetSelector.SelectFiles(openPaths, tab.FilePath, CompareGroupMode.SameName, _fileTypeDetector);

            var tabMenu = new ContextMenu();

            if (_sections.IsDualMode && section is { } currentSection)
            {
                SectionId otherSection = currentSection == SectionId.Primary ? SectionId.Secondary : SectionId.Primary;
                string otherLabel = otherSection == SectionId.Primary ? "Section 1" : "Section 2";

                var moveItem = new MenuItem { Header = $"Move to {otherLabel}" };
                moveItem.Click += (_, _) => MoveTabToSection(tab, otherSection);
                tabMenu.Items.Add(moveItem);

                var otherActive = _sections.GetActiveTab(otherSection);
                if (otherActive is { IsCompare: false } && !string.IsNullOrWhiteSpace(otherActive.FilePath))
                {
                    var cmpOtherItem = new MenuItem { Header = $"Compare with {otherLabel} ({Path.GetFileName(otherActive.FilePath)})" };
                    cmpOtherItem.Click += (_, _) => OpenCompareTab(tab.FilePath, otherActive.FilePath);
                    tabMenu.Items.Add(cmpOtherItem);
                }

                tabMenu.Items.Add(new Separator());
            }

            var renameFileItem = new MenuItem { Header = "Rename File..." };
            renameFileItem.Click += async (_, _) => await RenameFilesAsync([tab.FilePath]);
            tabMenu.Items.Add(renameFileItem);
            tabMenu.Items.Add(new Separator());

            var compareWithItem = new MenuItem { Header = "Compare with..." };
            compareWithItem.Click += (_, _) => OpenCompareTab(tab.FilePath, null);
            tabMenu.Items.Add(compareWithItem);

            if (_activeTab is { IsCompare: false } activeDoc && activeDoc != tab)
            {
                var compareWithActiveItem = new MenuItem
                {
                    Header = $"Compare with {Path.GetFileName(activeDoc.FilePath)}"
                };
                compareWithActiveItem.Click += (_, _) => OpenCompareTab(activeDoc.FilePath, tab.FilePath);
                tabMenu.Items.Add(compareWithActiveItem);
            }

            tabMenu.Items.Add(new Separator());

            var compareAllItem = new MenuItem
            {
                Header = $"Compare All ({allMatches.Count})",
                IsEnabled = allMatches.Count >= 2,
                ToolTip = allMatches.Count >= 2
                    ? $"Compare all {allMatches.Count} opened files at once"
                    : "Open at least 2 files to compare all"
            };
            compareAllItem.Click += (_, _) => OpenCompareGroupFromTab(tab, CompareGroupMode.All);
            tabMenu.Items.Add(compareAllItem);

            FileKind targetKind = _fileTypeDetector.Detect(tab.FilePath);
            var compareSameTypeItem = new MenuItem
            {
                Header = $"Compare All Same Type ({sameTypeMatches.Count})",
                IsEnabled = sameTypeMatches.Count >= 2,
                ToolTip = sameTypeMatches.Count >= 2
                    ? $"Compare all {sameTypeMatches.Count} opened {targetKind} files at once"
                    : $"Open at least 2 {targetKind} files to compare"
            };
            compareSameTypeItem.Click += (_, _) => OpenCompareGroupFromTab(tab, CompareGroupMode.SameType);
            tabMenu.Items.Add(compareSameTypeItem);

            string targetName = Path.GetFileName(tab.FilePath);
            var compareSameNameItem = new MenuItem
            {
                Header = $"Compare All Same Name ({sameNameMatches.Count})",
                IsEnabled = sameNameMatches.Count >= 2,
                ToolTip = sameNameMatches.Count >= 2
                    ? $"Compare all {sameNameMatches.Count} opened files named '{targetName}' at once"
                    : $"Open at least 2 files named '{targetName}' to compare"
            };
            compareSameNameItem.Click += (_, _) => OpenCompareGroupFromTab(tab, CompareGroupMode.SameName);
            tabMenu.Items.Add(compareSameNameItem);

            pill.ContextMenu = tabMenu;
        }
        else if (_sections.IsDualMode && section is { } cmpSection)
        {
            SectionId otherSection = cmpSection == SectionId.Primary ? SectionId.Secondary : SectionId.Primary;
            string otherLabel = otherSection == SectionId.Primary ? "Section 1" : "Section 2";
            var tabMenu = new ContextMenu();
            var moveItem = new MenuItem { Header = $"Move to {otherLabel}" };
            moveItem.Click += (_, _) => MoveTabToSection(tab, otherSection);
            tabMenu.Items.Add(moveItem);
            pill.ContextMenu = tabMenu;
        }

        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var titleBtn = new Button
        {
            Content = tab.IsCompare
                ? (tab.DisplayTitle ?? "Compare Files")
                : (tab.HasUnsavedChanges ? "● " : string.Empty) + Path.GetFileName(tab.FilePath),
            Background = System.Windows.Media.Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(2, 1, 2, 1),
            FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal,
            Cursor = System.Windows.Input.Cursors.Hand
        };
        titleBtn.SetResourceReference(Control.ForegroundProperty, "TextPrimaryBrush");
        titleBtn.Click += (_, _) => ActivateTab(tab);

        row.Children.Add(titleBtn);

        if (!tab.IsCompare)
        {
            string? groupId = ctrl_doc_center.ActiveGroupId ?? _appDataStore.GetActiveWorkspace().PinnedGroups.FirstOrDefault()?.Id;
            var activeGroup = groupId is not null
                ? _appDataStore.GetActiveWorkspace().PinnedGroups.FirstOrDefault(g => g.Id == groupId)
                : null;
            bool isPinned = activeGroup?.FilePaths.Any(p => string.Equals(p, tab.FilePath, StringComparison.OrdinalIgnoreCase)) == true;

            var pinBtn = new Button
            {
                Content = isPinned ? "Unpin" : "Pin",
                Style = (Style)FindResource("sc_btn"),
                Padding = new Thickness(5, 1, 5, 1),
                FontSize = 10,
                Margin = new Thickness(4, 0, 0, 0),
                ToolTip = isPinned ? "Unpin from active Document Center group" : "Pin to active Document Center group"
            };
            pinBtn.Click += (_, _) =>
            {
                string? targetGroupId = ctrl_doc_center.ActiveGroupId ?? _appDataStore.GetActiveWorkspace().PinnedGroups.FirstOrDefault()?.Id;
                if (targetGroupId is null) return;

                if (isPinned)
                {
                    _appDataStore.UnpinFileFromGroup(targetGroupId, tab.FilePath);
                    lbl_status_message.Text = $"Unpinned {Path.GetFileName(tab.FilePath)}";
                }
                else
                {
                    _appDataStore.PinFileToGroup(targetGroupId, tab.FilePath);
                    lbl_status_message.Text = $"Pinned {Path.GetFileName(tab.FilePath)}";
                }

                ctrl_doc_center.Refresh();
                RenderTabStrip();
            };

            row.Children.Add(pinBtn);
        }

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
        closeBtn.Click += async (_, _) => await CloseTabAsync(tab);

        row.Children.Add(closeBtn);
        pill.Child = row;
        return pill;
    }

    private void OnHomeClick(object sender, RoutedEventArgs e) => ShowHome();

    private void OnPinAllTabsClick(object sender, RoutedEventArgs e) => PinAllTabsToActiveGroup();

    private void PinAllTabsToActiveGroup()
    {
        if (_tabs.Count == 0) return;

        string? groupId = ctrl_doc_center.ActiveGroupId ?? _appDataStore.GetActiveWorkspace().PinnedGroups.FirstOrDefault()?.Id;
        if (groupId is null)
        {
            lbl_status_message.Text = "No group available to pin documents";
            return;
        }

        foreach (var tab in _tabs.Where(t => !t.IsCompare))
        {
            _appDataStore.PinFileToGroup(groupId, tab.FilePath);
        }

        ctrl_doc_center.Refresh();
        RenderTabStrip();
        lbl_status_message.Text = $"Pinned {_tabs.Count} document(s)";
    }

    private async void OnCloseAllTabsClick(object sender, RoutedEventArgs e) => await CloseAllTabsAsync();

    private async void OnEditModeButtonClick(object sender, RoutedEventArgs e)
    {
        if (_showingHome || _activeTab?.ViewerControl is not IEditableDocumentControl editable)
        {
            SyncEditModeButton(null);
            return;
        }

        bool desired = btn_edit_mode.IsChecked == true;
        bool changed = await editable.SetEditModeAsync(desired);
        if (!changed)
        {
            SyncEditModeButton(_activeTab);
        }
    }

    private async void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Tab && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            e.Handled = true;
            ctrl_workspace_picker.CycleWorkspace(forward: !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            return;
        }

        if ((e.Key == Key.PageDown || e.Key == Key.PageUp) &&
            Keyboard.Modifiers.HasFlag(ModifierKeys.Control) &&
            _tabs.Count > 0)
        {
            e.Handled = true;
            bool forward = e.Key == Key.PageDown;
            if (_showingHome || _activeTab is null)
            {
                ActivateTab(forward ? _tabs[0] : _tabs[^1]);
            }
            else if (_tabs.Count > 1)
            {
                int currentIndex = _tabs.IndexOf(_activeTab);
                int nextIndex = forward
                    ? (currentIndex + 1) % _tabs.Count
                    : (currentIndex - 1 + _tabs.Count) % _tabs.Count;
                ActivateTab(_tabs[nextIndex]);
            }
            return;
        }

        if (e.Key == Key.W &&
            Keyboard.Modifiers.HasFlag(ModifierKeys.Control) &&
            Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            e.Handled = true;
            await CloseAllTabsAsync();
            return;
        }

        if (e.Key == Key.D && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            e.Handled = true;
            OnCompareFilesClick(this, new RoutedEventArgs());
            return;
        }

        if (_showingHome)
        {
            if (e.Key == Key.F2 && Keyboard.Modifiers == ModifierKeys.None)
            {
                if (ctrl_doc_center.TryRequestRenameSelected())
                {
                    e.Handled = true;
                }
            }
            return;
        }

        if (e.Key == Key.System && e.SystemKey == Key.Z && Keyboard.Modifiers == ModifierKeys.Alt)
        {
            if (_activeTab?.ViewerControl is TextFileViewerControl wrapTextViewer)
            {
                e.Handled = true;
                wrapTextViewer.ToggleLineWrap();
                return;
            }
            if (_activeTab?.ViewerControl is FileCompareControl wrapCompareViewer)
            {
                e.Handled = true;
                wrapCompareViewer.ToggleLineWrap();
                return;
            }
        }

        if (_activeTab?.ViewerControl is FileCompareControl compareViewer && e.Key == Key.F7)
        {
            e.Handled = true;
            compareViewer.NavigateDiff(!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            return;
        }

        if (_activeTab?.ViewerControl is MultiFileCompareControl multiCompareViewer && e.Key == Key.F7)
        {
            e.Handled = true;
            multiCompareViewer.NavigateDiff(!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            return;
        }

        if (_activeTab?.ViewerControl is TextFileViewerControl textViewer)
        {
            if (e.Key == Key.F3)
            {
                e.Handled = true;
                textViewer.ActivateSearch();
                return;
            }
            if (e.Key == Key.F5)
            {
                e.Handled = true;
                textViewer.NavigateSearch(!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
                return;
            }
            if (Keyboard.Modifiers == ModifierKeys.Shift &&
                !textViewer.IsEditMode &&
                Keyboard.FocusedElement is not TextBox)
            {
                if (e.Key == Key.V)
                {
                    e.Handled = true;
                    await textViewer.ApplyAttentionLinesAsync(AttentionLineApplyMode.Paste);
                    return;
                }
                if (e.Key == Key.I)
                {
                    e.Handled = true;
                    await textViewer.ApplyAttentionLinesAsync(AttentionLineApplyMode.Insert);
                    return;
                }
            }
        }

        if (_activeTab?.ViewerControl is not IEditableDocumentControl editable)
        {
            return;
        }

        if (e.Key == Key.F2 && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            if (!editable.IsEditMode)
            {
                await editable.SetEditModeAsync(true);
                SyncEditModeButton(_activeTab);
            }
        }
        else if (e.Key == Key.E && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            e.Handled = true;
            await editable.SetEditModeAsync(!editable.IsEditMode);
            SyncEditModeButton(_activeTab);
        }
        else if (editable.IsEditMode && e.Key == Key.S && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            e.Handled = true;
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                await editable.SaveAsAsync();
            }
            else
            {
                await editable.SaveAsync();
            }
        }
    }

    private void UpdateStatusMaxLineInfo(MaxLineLengthInfo? info)
    {
        if (info is null || info.Value.LineNumber <= 0)
        {
            lbl_status_max_line.Visibility = Visibility.Collapsed;
            lbl_status_max_line.Text = string.Empty;
            return;
        }

        lbl_status_max_line.Text = $"Max line: {info.Value.Length:N0} chars (Ln {info.Value.LineNumber:N0})";
        lbl_status_max_line.Visibility = Visibility.Visible;
    }

    private void OnStatusMaxLineClick(object sender, MouseButtonEventArgs e)
    {
        if (!_showingHome &&
            _activeTab?.ViewerControl is TextFileViewerControl tv &&
            tv.MaxLineInfo is { LineNumber: > 0 } info)
        {
            tv.JumpToLine(info.LineNumber);
        }
    }

    private ILineIndexedFileSource? ResolveOpenAttentionSource(string fileNameKey, string excludeFilePath)
    {
        if (string.IsNullOrWhiteSpace(fileNameKey)) return null;

        string normalizedExclude = Path.GetFullPath(excludeFilePath);
        var config = _appDataStore.GetTextAttentionConfig(fileNameKey);
        string? configuredSource = !string.IsNullOrWhiteSpace(config.SourceFilePath)
            ? Path.GetFullPath(config.SourceFilePath)
            : null;

        // First prefer an open tab matching the explicitly configured source path
        if (configuredSource is not null)
        {
            foreach (var tab in _tabs)
            {
                if (tab.IsCompare || tab.ViewerControl is not TextFileViewerControl tv || tv.CurrentSource is null) continue;
                if (string.Equals(Path.GetFullPath(tab.FilePath), configuredSource, StringComparison.OrdinalIgnoreCase))
                {
                    return tv.CurrentSource;
                }
            }
        }

        // Otherwise fallback to any other open text tab with the same file name
        foreach (var tab in _tabs)
        {
            if (tab.IsCompare || tab.ViewerControl is not TextFileViewerControl tv || tv.CurrentSource is null) continue;
            string tabFull = Path.GetFullPath(tab.FilePath);
            if (string.Equals(tabFull, normalizedExclude, StringComparison.OrdinalIgnoreCase)) continue;
            if (string.Equals(TextAttentionService.GetFileNameKey(tabFull), fileNameKey, StringComparison.OrdinalIgnoreCase))
            {
                return tv.CurrentSource;
            }
        }

        return null;
    }

    private void RefreshAttentionLinesForFileName(string fileNameKey)
    {
        if (string.IsNullOrWhiteSpace(fileNameKey)) return;

        foreach (var tab in _tabs)
        {
            if (tab.IsCompare || tab.ViewerControl is not TextFileViewerControl tv) continue;
            if (string.Equals(TextAttentionService.GetFileNameKey(tab.FilePath), fileNameKey, StringComparison.OrdinalIgnoreCase))
            {
                tv.ReloadAttentionConfig();
            }
        }
    }

    private async void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_bypassClosePrompt) return;
        var dirtyTabs = _tabs.Where(t => t.HasUnsavedChanges).ToList();
        if (dirtyTabs.Count == 0) return;

        // Cancel immediate close so async Save/Discard prompts can complete safely
        e.Cancel = true;

        foreach (var tab in dirtyTabs)
        {
            if (tab.ViewerControl is IEditableDocumentControl editable && editable.HasUnsavedChanges)
            {
                ActivateTab(tab);
                if (!await editable.ConfirmDiscardOrSaveAsync())
                {
                    return;
                }
            }
        }

        _bypassClosePrompt = true;
        Close();
    }

    private void OnTextSyncToggled(object sender, RoutedEventArgs e)
    {
        bool enabled = btn_text_sync.IsChecked == true;
        _textSyncCoordinator.IsEnabled = enabled;
        btn_text_sync.Content = enabled ? "Text Sync: ON" : "Text Sync: OFF";

        if (enabled && !_showingHome && _activeTab is { ViewerControl: TextFileViewerControl activeViewer })
        {
            var pos = activeViewer.GetCurrentCursorPosition();
            if (pos.HasValue)
            {
                OnTextTabCursorPositionChanged(_activeTab, pos.Value);
            }
        }
        else if (!enabled)
        {
            _textSyncCoordinator.ClearLastPosition();
        }

        lbl_status_message.Text = enabled
            ? "Text Sync ON: cursor position synced across text tabs"
            : "Text Sync OFF";
    }

    private void OnTextTabCursorPositionChanged(DocumentTab sourceTab, TextCursorPosition position)
    {
        if (!_textSyncCoordinator.IsEnabled)
        {
            return;
        }

        var textTabs = _tabs.Where(t => !t.IsCompare && t.ViewerControl is TextFileViewerControl);
        _textSyncCoordinator.TryBroadcast(
            sourceTab,
            position,
            textTabs,
            (targetTab, pos) =>
            {
                if (targetTab.ViewerControl is TextFileViewerControl targetViewer)
                {
                    targetViewer.ApplySyncedCursorPosition(pos, scrollIntoView: !_showingHome && _activeTab == targetTab);
                }
            });
    }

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
        if (_inlineAutoCompareControl is not null)
        {
            _inlineAutoCompareControl.ClickToCopyEnabled = enabled;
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
        _inlineAutoCompareControl?.RefreshTheme();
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

    // -------------------------------------------------------------------------
    // Dual Section View & Auto Compare
    // -------------------------------------------------------------------------

    private void OnDualSectionToggleClick(object sender, RoutedEventArgs e)
    {
        bool enable = btn_dual_section.IsChecked == true;
        btn_dual_section.Content = enable ? "Dual View: ON" : "Dual View: OFF";
        btn_section_orientation.Visibility = enable ? Visibility.Visible : Visibility.Collapsed;

        if (enable)
        {
            _sections.EnableDualMode();
            ApplyDualSectionOrientation(_sections.Orientation);

            grid_tab_content.Children.Clear();
            grid_tab_content.Visibility = Visibility.Collapsed;

            if (!_showingHome || _tabs.Count > 0)
            {
                _showingHome = false;
                ctrl_doc_center.Visibility = Visibility.Collapsed;
                grid_dual_container.Visibility = Visibility.Visible;
            }

            SyncDualSectionContentHosts();
            UpdateSectionFocusBorders();
            RenderTabStrip();

            var focusedActive = _sections.GetActiveTab(_sections.FocusedSection);
            if (focusedActive is not null)
            {
                _activeTab = focusedActive;
                UpdateHeaderForFocusedTab(focusedActive);
            }

            _ = EvaluateAutoCompareAsync();
            lbl_status_message.Text = $"Dual Section View ON ({_sections.Orientation})";
        }
        else
        {
            HideAutoCompareInlineDiff();
            border_auto_compare_bar.Visibility = Visibility.Collapsed;
            _currentAutoCompareMatch = null;
            _autoCompareVersion++;

            ClearDualSectionContentHosts();
            _sections.DisableDualMode();

            grid_dual_container.Visibility = Visibility.Collapsed;

            if (!_showingHome && _sections.PrimaryActiveTab is { } primaryActive)
            {
                ActivateTab(primaryActive);
            }
            else
            {
                RenderTabStrip();
            }

            lbl_status_message.Text = "Dual Section View OFF";
        }
    }

    private void OnSectionOrientationToggleClick(object sender, RoutedEventArgs e)
    {
        var orientation = _sections.ToggleOrientation();
        ApplyDualSectionOrientation(orientation);
        lbl_status_message.Text = orientation == SectionOrientation.Horizontal
            ? "Dual Section layout: Horizontal (Left | Right)"
            : "Dual Section layout: Vertical (Top / Bottom)";
    }

    private void ApplyDualSectionOrientation(SectionOrientation orientation)
    {
        if (orientation == SectionOrientation.Horizontal)
        {
            btn_section_orientation.Content = "◫ Horizontal";

            col_dual_primary.Width = new GridLength(1, GridUnitType.Star);
            col_dual_splitter.Width = new GridLength(5);
            col_dual_secondary.Width = new GridLength(1, GridUnitType.Star);

            row_dual_primary.Height = new GridLength(1, GridUnitType.Star);
            row_dual_splitter.Height = new GridLength(0);
            row_dual_secondary.Height = new GridLength(0);

            Grid.SetRow(border_section_primary, 0);
            Grid.SetColumn(border_section_primary, 0);

            Grid.SetRow(splitter_dual_sections, 0);
            Grid.SetColumn(splitter_dual_sections, 1);
            splitter_dual_sections.Width = 5;
            splitter_dual_sections.Height = double.NaN;
            splitter_dual_sections.ResizeDirection = GridResizeDirection.Columns;
            splitter_dual_sections.Cursor = Cursors.SizeWE;

            Grid.SetRow(border_section_secondary, 0);
            Grid.SetColumn(border_section_secondary, 2);
        }
        else
        {
            btn_section_orientation.Content = "⬒ Vertical";

            col_dual_primary.Width = new GridLength(1, GridUnitType.Star);
            col_dual_splitter.Width = new GridLength(0);
            col_dual_secondary.Width = new GridLength(0);

            row_dual_primary.Height = new GridLength(1, GridUnitType.Star);
            row_dual_splitter.Height = new GridLength(5);
            row_dual_secondary.Height = new GridLength(1, GridUnitType.Star);

            Grid.SetRow(border_section_primary, 0);
            Grid.SetColumn(border_section_primary, 0);

            Grid.SetRow(splitter_dual_sections, 1);
            Grid.SetColumn(splitter_dual_sections, 0);
            splitter_dual_sections.Width = double.NaN;
            splitter_dual_sections.Height = 5;
            splitter_dual_sections.ResizeDirection = GridResizeDirection.Rows;
            splitter_dual_sections.Cursor = Cursors.SizeNS;

            Grid.SetRow(border_section_secondary, 2);
            Grid.SetColumn(border_section_secondary, 0);
        }
    }

    private void ClearDualSectionContentHosts()
    {
        grid_section1_content.Children.Clear();
        grid_section2_content.Children.Clear();
    }

    private void SyncDualSectionContentHosts()
    {
        ClearDualSectionContentHosts();

        if (_sections.PrimaryActiveTab is { } primaryTab)
        {
            grid_section1_content.Children.Add(primaryTab.ViewerControl);
            panel_section1_empty.Visibility = Visibility.Collapsed;
        }
        else
        {
            panel_section1_empty.Visibility = Visibility.Visible;
        }

        if (_sections.SecondaryActiveTab is { } secondaryTab)
        {
            grid_section2_content.Children.Add(secondaryTab.ViewerControl);
            panel_section2_empty.Visibility = Visibility.Collapsed;
        }
        else
        {
            panel_section2_empty.Visibility = Visibility.Visible;
        }
    }

    private void SetFocusedSection(SectionId section)
    {
        if (!_sections.IsDualMode) return;
        _sections.FocusedSection = section;
        UpdateSectionFocusBorders();

        var tab = _sections.GetActiveTab(section);
        if (tab is not null && _activeTab != tab)
        {
            _activeTab = tab;
            UpdateHeaderForFocusedTab(tab);
        }
    }

    private void UpdateSectionFocusBorders()
    {
        bool primaryFocused = _sections.FocusedSection == SectionId.Primary;
        border_section_primary.SetResourceReference(
            Border.BorderBrushProperty,
            primaryFocused ? "AccentBrush" : "BorderSubtleBrush");
        border_section_secondary.SetResourceReference(
            Border.BorderBrushProperty,
            primaryFocused ? "BorderSubtleBrush" : "AccentBrush");
    }

    private void MoveTabToSection(DocumentTab tab, SectionId targetSection)
    {
        if (!_sections.MoveTab(tab, targetSection)) return;

        _activeTab = tab;
        SyncDualSectionContentHosts();
        UpdateSectionFocusBorders();
        UpdateHeaderForFocusedTab(tab);
        RenderTabStrip();
        _ = EvaluateAutoCompareAsync();
    }

    private void OnPrimarySectionMouseDown(object sender, MouseButtonEventArgs e) =>
        SetFocusedSection(SectionId.Primary);

    private void OnSecondarySectionMouseDown(object sender, MouseButtonEventArgs e) =>
        SetFocusedSection(SectionId.Secondary);

    private void OnSectionDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnPrimarySectionDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
        {
            e.Handled = true;
            foreach (string file in files)
            {
                await OpenFileAsync(file, activateTab: true, targetSection: SectionId.Primary);
            }
        }
    }

    private async void OnSecondarySectionDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
        {
            e.Handled = true;
            foreach (string file in files)
            {
                await OpenFileAsync(file, activateTab: true, targetSection: SectionId.Secondary);
            }
        }
    }

    private async Task EvaluateAutoCompareAsync()
    {
        int version = ++_autoCompareVersion;

        if (!_sections.IsDualMode || _showingHome)
        {
            HideAutoCompareBar();
            return;
        }

        var primary = _sections.PrimaryActiveTab;
        var secondary = _sections.SecondaryActiveTab;
        var match = DualSectionAutoCompareService.EvaluateActiveTabMatch(
            primary?.FilePath,
            primary?.IsCompare ?? true,
            secondary?.FilePath,
            secondary?.IsCompare ?? true);

        if (match is null)
        {
            HideAutoCompareBar();
            return;
        }

        _currentAutoCompareMatch = match.Value;
        border_auto_compare_bar.Visibility = Visibility.Visible;

        if (match.Value.IsSameFullPath)
        {
            lbl_auto_compare_summary.Text = $"{match.Value.FileName} — Same file open in both sections (identical)";
            if (btn_auto_compare_inline.IsChecked == true)
            {
                await RefreshInlineAutoCompareControlAsync(match.Value);
            }
            return;
        }

        lbl_auto_compare_summary.Text = $"{match.Value.FileName} — Comparing active tabs...";

        try
        {
            FileKind leftKind = _fileTypeDetector.Detect(match.Value.LeftPath);
            FileKind rightKind = _fileTypeDetector.Detect(match.Value.RightPath);
            bool bothBinaryLike = IsBinaryCompareKind(leftKind) || IsBinaryCompareKind(rightKind);

            string summary;
            if (bothBinaryLike)
            {
                var meta = await _fileCompareService.CompareBinaryMetadataAsync(match.Value.LeftPath, match.Value.RightPath);
                summary = DualSectionAutoCompareService.FormatBinaryDiffSummary(match.Value, meta);
            }
            else
            {
                var diff = await _fileCompareService.CompareTextFilesAsync(match.Value.LeftPath, match.Value.RightPath);
                summary = DualSectionAutoCompareService.FormatTextDiffSummary(match.Value, diff);
            }

            if (version != _autoCompareVersion) return;

            lbl_auto_compare_summary.Text = summary;
            if (btn_auto_compare_inline.IsChecked == true)
            {
                await RefreshInlineAutoCompareControlAsync(match.Value);
            }
        }
        catch (Exception ex)
        {
            if (version != _autoCompareVersion) return;
            lbl_auto_compare_summary.Text = $"{match.Value.FileName} — Compare failed: {ex.Message}";
        }
    }

    private static bool IsBinaryCompareKind(FileKind kind) =>
        kind is FileKind.Image or FileKind.Pdf or FileKind.Docx or FileKind.Xlsx or FileKind.Sqlite;

    private void HideAutoCompareBar()
    {
        _currentAutoCompareMatch = null;
        border_auto_compare_bar.Visibility = Visibility.Collapsed;
        HideAutoCompareInlineDiff();
    }

    private void HideAutoCompareInlineDiff()
    {
        btn_auto_compare_inline.IsChecked = false;
        btn_auto_compare_inline.Content = "Show Inline Diff";
        grid_auto_compare_inline_host.Visibility = Visibility.Collapsed;
        grid_dual_split.Visibility = Visibility.Visible;
    }

    private async void OnAutoCompareInlineToggleClick(object sender, RoutedEventArgs e)
    {
        bool show = btn_auto_compare_inline.IsChecked == true && _currentAutoCompareMatch is not null;
        btn_auto_compare_inline.IsChecked = show;
        btn_auto_compare_inline.Content = show ? "Hide Inline Diff" : "Show Inline Diff";

        if (!show)
        {
            grid_auto_compare_inline_host.Visibility = Visibility.Collapsed;
            grid_dual_split.Visibility = Visibility.Visible;
            return;
        }

        await RefreshInlineAutoCompareControlAsync(_currentAutoCompareMatch!.Value);
        grid_dual_split.Visibility = Visibility.Collapsed;
        grid_auto_compare_inline_host.Visibility = Visibility.Visible;
    }

    private async Task RefreshInlineAutoCompareControlAsync(SectionCompareMatch match)
    {
        var available = _tabs
            .Where(t => !t.IsCompare && !string.IsNullOrWhiteSpace(t.FilePath))
            .Select(t => t.FilePath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (_inlineAutoCompareControl is null)
        {
            _inlineAutoCompareControl = new FileCompareControl
            {
                ClickToCopyEnabled = btn_click_to_copy.IsChecked == true
            };
            _inlineAutoCompareControl.Initialize(_fileCompareService, _fileTypeDetector, _clipboardService, available, match.LeftPath, match.RightPath);
            grid_auto_compare_inline_host.Children.Clear();
            grid_auto_compare_inline_host.Children.Add(_inlineAutoCompareControl);
        }
        else
        {
            _inlineAutoCompareControl.UpdateAvailableFiles(available);
            await _inlineAutoCompareControl.SetFilesAsync(match.LeftPath, match.RightPath);
        }
    }

    private void OnAutoCompareOpenTabClick(object sender, RoutedEventArgs e)
    {
        if (_currentAutoCompareMatch is { } match)
        {
            OpenCompareTab(match.LeftPath, match.RightPath);
        }
    }
}
