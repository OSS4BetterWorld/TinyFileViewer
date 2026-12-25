using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Application.Telemetry;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Files;
using TinyFileViewer.Infrastructure.Parsing;
using TinyFileViewer.Presentation.Virtualization;

namespace TinyFileViewer.Presentation.Controls;

public partial class TextFileViewerControl : UserControl, IEditableDocumentControl
{
    private ILineIndexedFileSource? _source;
    private IClipboardService? _clipboard;
    private ITextDocumentService _textDocumentService = new TextDocumentService();

    // View Mode Search state
    private IReadOnlyList<TextSearchMatch> _searchMatches = [];
    private int _currentMatchIndex = -1;
    private string _activeSearchQuery = string.Empty;
    private IReadOnlyList<string> _activeSearchTerms = [];
    private StringComparison _activeSearchComparison = StringComparison.OrdinalIgnoreCase;
    private SearchFilterMode _activeFilterMode = SearchFilterMode.All;
    private bool _activeMultiMatch;
    private SearchMatchLogic _activeMatchLogic = SearchMatchLogic.Any;
    private bool _isListFiltered;
    private VirtualizingTextLineList? _currentLineList;
    private bool _isResettingSearch;
    private readonly LatestSearchRunner _searchRunner = new();

    private readonly HashSet<int> _highlightedLines = [];
    private Action<IReadOnlyCollection<int>>? _onHighlightsChanged;

    // Attention Lines state (shared by file name)
    private IAppDataStore? _appDataStore;
    private Func<string, string, ILineIndexedFileSource?>? _resolveAttentionSource;
    private TextAttentionConfig _attentionConfig = new();
    private readonly HashSet<int> _attentionLines = [];
    private AttentionLineCompareSummary? _attentionSummary;
    private string? _resolvedAttentionSourcePath;
    private Dictionary<int, string> _attentionSourceLines = [];

    // Max line length stats state
    private int _maxLineScanVersion;
    public MaxLineLengthInfo? MaxLineInfo { get; private set; }

    // Code folding state (YAML, JSON, code files)
    private IReadOnlyList<FoldableRegion> _foldRegions = [];
    private readonly Dictionary<int, FoldableRegion> _foldRegionsByStart = [];
    private readonly HashSet<int> _collapsedFoldStarts = [];
    private int[]? _searchFilteredLineNumbers;

    private double _zoom = 1.0;
    private bool _isPanning;
    private Point _panStart;
    private double _panStartH;
    private double _panStartV;
    private ScrollViewer? _listScrollViewer;
    private ISyntaxHighlighter? _syntaxHighlighter;
    private bool[]? _inBlockCommentAtLineStart;
    private bool _isUpdatingSyntaxCombo;
    private bool _autoDetectSyntax;

    // SQL Side Panel state
    private const int MaxSqlPreviewChars = 256_000;
    private readonly ISqlQueryAnalyzer _sqlQueryAnalyzer = new SqlQueryAnalyzer();
    private SqlQueryInsights _sqlInsights = SqlQueryInsights.Empty;
    private bool _sqlInputTruncated;
    private int _activeSqlLineNumber;
    private int _lastSqlEditorLineIndex = -1;
    private bool _isSqlPanelExpanded = true;
    private bool _isUpdatingSqlToggle;
    private double _sqlPanelWidth = 340;

    // Edit Mode state
    private bool _isEditMode;
    private bool _hasUnsavedChanges;
    private bool _suppressEditorTextChanged;
    private TextDocumentContent? _loadedDocument;
    private string _savedText = string.Empty;
    private int _lastGutterLineCount = -1;
    private bool _isApplyingSyncedCursor;

    public static readonly DependencyProperty SyntaxContextProperty = DependencyProperty.Register(
        nameof(SyntaxContext),
        typeof(SyntaxHighlightContext),
        typeof(TextFileViewerControl),
        new PropertyMetadata(null));

    public SyntaxHighlightContext? SyntaxContext
    {
        get => (SyntaxHighlightContext?)GetValue(SyntaxContextProperty);
        set => SetValue(SyntaxContextProperty, value);
    }

    public static readonly DependencyProperty SearchContextProperty = DependencyProperty.Register(
        nameof(SearchContext),
        typeof(SearchHighlightContext),
        typeof(TextFileViewerControl),
        new PropertyMetadata(null));

    public SearchHighlightContext? SearchContext
    {
        get => (SearchHighlightContext?)GetValue(SearchContextProperty);
        set => SetValue(SearchContextProperty, value);
    }

    public static readonly DependencyProperty LineTextWrappingProperty = DependencyProperty.Register(
        nameof(LineTextWrapping),
        typeof(TextWrapping),
        typeof(TextFileViewerControl),
        new PropertyMetadata(TextWrapping.NoWrap));

    public TextWrapping LineTextWrapping
    {
        get => (TextWrapping)GetValue(LineTextWrappingProperty);
        set => SetValue(LineTextWrappingProperty, value);
    }

    private bool _isUpdatingWrap;

    public bool ClickToCopyEnabled { get; set; }
    public bool IsEditMode => _isEditMode;
    public bool HasUnsavedChanges => _hasUnsavedChanges;
    public string CurrentEditorText => txt_text_editor.Text;
    public string CurrentFilePath => _source?.FilePath ?? string.Empty;
    public ILineIndexedFileSource? CurrentSource => _source;

    public event EventHandler<string>? StatusChanged;
    public event EventHandler<bool>? DirtyStateChanged;
    public event EventHandler<bool>? EditModeChanged;
    public event EventHandler<string>? FileSaved;
    public event EventHandler<string>? EditorTextChanged;
    public event EventHandler<string>? AttentionConfigChanged;
    public event EventHandler<MaxLineLengthInfo?>? MaxLineInfoChanged;
    public event EventHandler<TextCursorPosition>? CursorPositionChanged;

    public TextFileViewerControl()
    {
        InitializeComponent();
    }

    public void RefreshTheme()
    {
        RefreshVisibleHighlights();
        RefreshVisibleSyntaxTokens();
    }

    public void LoadSource(
        ILineIndexedFileSource source,
        IClipboardService clipboard,
        IReadOnlyCollection<int>? initialHighlightedLines = null,
        Action<IReadOnlyCollection<int>>? onHighlightsChanged = null,
        ISyntaxHighlighter? syntaxHighlighter = null,
        bool autoDetectSyntax = false,
        ITextDocumentService? textDocumentService = null,
        IAppDataStore? appDataStore = null,
        Func<string, string, ILineIndexedFileSource?>? resolveAttentionSource = null)
    {
        _source = source;
        _clipboard = clipboard;
        ResetSearchState();
        _onHighlightsChanged = onHighlightsChanged;
        _syntaxHighlighter = syntaxHighlighter;
        _autoDetectSyntax = autoDetectSyntax;
        _appDataStore = appDataStore;
        _resolveAttentionSource = resolveAttentionSource;
        if (textDocumentService is not null)
        {
            _textDocumentService = textDocumentService;
        }

        _highlightedLines.Clear();
        if (initialHighlightedLines is not null)
        {
            foreach (int line in initialHighlightedLines) _highlightedLines.Add(line);
        }

        ConfigureSyntaxSelector(source.FilePath, autoDetectSyntax);

        _currentLineList = new VirtualizingTextLineList(source);
        _isListFiltered = false;
        lst_text_virtual.ItemsSource = _currentLineList;
        txt_range_start.Text = "1";
        txt_range_end.Text = Math.Min(100, Math.Max(1, source.LineCount)).ToString();
        ReloadAttentionConfig();
        ScheduleMaxLineLengthScan(source);
        string langSuffix = SyntaxContext is not null && SyntaxContext.Language.Id != _syntaxHighlighter?.PlainLanguage.Id
            ? $" | {SyntaxContext.Language.DisplayName}"
            : string.Empty;
        StatusChanged?.Invoke(this, $"Loaded {source.LineCount:N0} lines ({source.EncodingName}){langSuffix}");
    }

    public void RefreshViewSource(ILineIndexedFileSource newSource)
    {
        _source = newSource;
        ResetSearchState();
        ConfigureSyntaxSelector(newSource.FilePath, _autoDetectSyntax);
        _currentLineList = new VirtualizingTextLineList(newSource);
        _isListFiltered = false;
        lst_text_virtual.ItemsSource = _currentLineList;
        txt_range_start.Text = "1";
        txt_range_end.Text = Math.Min(100, Math.Max(1, newSource.LineCount)).ToString();
        ReloadAttentionConfig();
        ScheduleMaxLineLengthScan(newSource);
    }

    public async Task<bool> SetEditModeAsync(bool enabled)
    {
        if (_source is null) return false;
        if (_isEditMode == enabled) return true;

        if (enabled)
        {
            if (_source.SizeBytes > _textDocumentService.MaxEditableSizeBytes)
            {
                MessageBox.Show(
                    Window.GetWindow(this),
                    $"This file is {_source.SizeBytes / (1024.0 * 1024.0):F1} MB, which exceeds the {_textDocumentService.MaxEditableSizeBytes / (1024.0 * 1024.0):F0} MB limit for full-buffer text editing.",
                    "File Too Large to Edit",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }

            if (_source.SizeBytes > _textDocumentService.WarningSizeBytes)
            {
                var confirm = MessageBox.Show(
                    Window.GetWindow(this),
                    $"This file is {_source.SizeBytes / (1024.0 * 1024.0):F1} MB. Loading the full text into Edit Mode may use extra memory.\n\nContinue?",
                    "Large File Edit Warning",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (confirm != MessageBoxResult.Yes)
                {
                    return false;
                }
            }

            try
            {
                StatusChanged?.Invoke(this, "Loading text for editing...");
                _loadedDocument = await _textDocumentService.LoadForEditAsync(_source.FilePath);
                _savedText = _loadedDocument.Text;

                _suppressEditorTextChanged = true;
                txt_text_editor.Text = _savedText;
                txt_text_editor.IsUndoEnabled = false;
                txt_text_editor.IsUndoEnabled = true;
                _suppressEditorTextChanged = false;

                UpdateDirtyState(false);
                UpdateEditorMetaBadge();
                UpdateEditorLineNumbers(force: true);
                ApplyEditorZoom();

                _isEditMode = true;
                tb_text_actions.Visibility = Visibility.Collapsed;
                lst_text_virtual.Visibility = Visibility.Collapsed;
                tb_text_edit_actions.Visibility = Visibility.Visible;
                grid_text_editor.Visibility = Visibility.Visible;
                txt_text_editor.Focus();

                EditModeChanged?.Invoke(this, true);
                UpdateEditorCaretStatus();
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(Window.GetWindow(this), ex.Message, "Unable to Enter Edit Mode", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }
        else
        {
            if (!await ConfirmDiscardOrSaveAsync())
            {
                return false;
            }

            _isEditMode = false;
            tb_text_edit_actions.Visibility = Visibility.Collapsed;
            grid_text_editor.Visibility = Visibility.Collapsed;
            tb_text_actions.Visibility = Visibility.Visible;
            lst_text_virtual.Visibility = Visibility.Visible;

            EditModeChanged?.Invoke(this, false);
            StatusChanged?.Invoke(this, $"View Mode ({_source.LineCount:N0} lines)");
            return true;
        }
    }

    public async Task<bool> ConfirmDiscardOrSaveAsync()
    {
        if (!_hasUnsavedChanges) return true;

        string name = _loadedDocument is not null ? Path.GetFileName(_loadedDocument.FilePath) : "this file";
        var choice = MessageBox.Show(
            Window.GetWindow(this),
            $"You have unsaved changes in '{name}'.\n\nSave changes before continuing?",
            "Unsaved Changes",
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

        // Discard
        _suppressEditorTextChanged = true;
        txt_text_editor.Text = _savedText;
        _suppressEditorTextChanged = false;
        UpdateDirtyState(false);
        return true;
    }

    public async Task<bool> SaveAsync()
    {
        if (!_isEditMode || _loadedDocument is null) return false;
        return await SaveToPathAsync(_loadedDocument.FilePath);
    }

    public async Task<bool> SaveAsAsync()
    {
        if (!_isEditMode || _loadedDocument is null) return false;

        string ext = Path.GetExtension(_loadedDocument.FilePath);
        var dialog = new SaveFileDialog
        {
            Title = "Save Text File As",
            InitialDirectory = Path.GetDirectoryName(_loadedDocument.FilePath) ?? Environment.CurrentDirectory,
            FileName = Path.GetFileName(_loadedDocument.FilePath),
            Filter = string.IsNullOrEmpty(ext)
                ? "All Files (*.*)|*.*"
                : $"Current Type (*{ext})|*{ext}|Text Files (*.txt)|*.txt|All Files (*.*)|*.*"
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return false;
        }

        return await SaveToPathAsync(dialog.FileName);
    }

    private async Task<bool> SaveToPathAsync(string targetPath)
    {
        if (_loadedDocument is null) return false;

        try
        {
            var updated = _loadedDocument with
            {
                FilePath = targetPath,
                Text = txt_text_editor.Text
            };

            await _textDocumentService.SaveAsync(updated, targetPath);

            _loadedDocument = updated;
            _savedText = updated.Text;
            UpdateDirtyState(false);
            UpdateEditorMetaBadge();

            StatusChanged?.Invoke(this, $"Saved {Path.GetFileName(targetPath)} ({_loadedDocument.EncodingWebName.ToUpperInvariant()}, {FormatEol(_loadedDocument.LineEnding)})");
            FileSaved?.Invoke(this, targetPath);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(Window.GetWindow(this), ex.Message, "Save Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusChanged?.Invoke(this, $"Save failed: {ex.Message}");
            return false;
        }
    }

    private void UpdateDirtyState(bool isDirty)
    {
        if (_hasUnsavedChanges == isDirty) return;
        _hasUnsavedChanges = isDirty;
        DirtyStateChanged?.Invoke(this, isDirty);
    }

    private void UpdateEditorMetaBadge()
    {
        if (_loadedDocument is null) return;
        string bom = _loadedDocument.HasBom ? " BOM" : string.Empty;
        string enc = _loadedDocument.EncodingWebName.ToUpperInvariant() + bom;
        lbl_edit_meta.Text = $"{enc} | {FormatEol(_loadedDocument.LineEnding)}";
    }

    private static string FormatEol(LineEndingStyle style) => style switch
    {
        LineEndingStyle.Lf => "LF",
        LineEndingStyle.Cr => "CR",
        _ => "CRLF"
    };

    private void UpdateEditorLineNumbers(bool force = false)
    {
        int lineCount = Math.Max(1, txt_text_editor.LineCount);
        if (lineCount <= 1 && !string.IsNullOrEmpty(txt_text_editor.Text))
        {
            lineCount = 1;
            string t = txt_text_editor.Text;
            for (int i = 0; i < t.Length; i++)
            {
                if (t[i] == '\n') lineCount++;
            }
        }

        if (!force && lineCount == _lastGutterLineCount) return;
        _lastGutterLineCount = lineCount;

        // Avoid huge string rebuild on gigantic files
        if (lineCount > 25_000)
        {
            lbl_edit_line_numbers.Text = "…";
            return;
        }

        var sb = new StringBuilder(lineCount * 6);
        for (int i = 1; i <= lineCount; i++)
        {
            if (i > 1) sb.Append('\n');
            sb.Append(i);
        }
        lbl_edit_line_numbers.Text = sb.ToString();
    }

    private void UpdateEditorCaretStatus()
    {
        if (!_isEditMode || _loadedDocument is null) return;
        int caret = txt_text_editor.CaretIndex;
        int lineIdx = txt_text_editor.GetLineIndexFromCharacterIndex(caret);
        int colIdx = lineIdx >= 0 ? caret - txt_text_editor.GetCharacterIndexFromLineIndex(lineIdx) : 0;
        string dirtyPrefix = _hasUnsavedChanges ? "● Unsaved | " : string.Empty;
        StatusChanged?.Invoke(this,
            $"{dirtyPrefix}Edit Mode — Ln {lineIdx + 1:N0}, Col {colIdx + 1:N0} | {Math.Max(1, txt_text_editor.LineCount):N0} lines | {txt_text_editor.Text.Length:N0} chars");
    }

    private void OnEditorTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressEditorTextChanged) return;
        UpdateDirtyState(!string.Equals(txt_text_editor.Text, _savedText, StringComparison.Ordinal));
        UpdateEditorLineNumbers();
        UpdateEditorCaretStatus();
        if (IsSqlLanguageActive() && _isSqlPanelExpanded)
        {
            RefreshSqlInsights(force: true);
        }
        UpdateMaxLineInfo(TextLineStatsService.ComputeMaxLineLength(txt_text_editor.Text));
        EditorTextChanged?.Invoke(this, txt_text_editor.Text);
    }

    private void OnEditorSelectionChanged(object sender, RoutedEventArgs e)
    {
        UpdateEditorCaretStatus();
        if (IsSqlLanguageActive() && _isSqlPanelExpanded && _isEditMode)
        {
            int caretLine = Math.Max(0, txt_text_editor.GetLineIndexFromCharacterIndex(txt_text_editor.CaretIndex));
            if (caretLine != _lastSqlEditorLineIndex)
            {
                RefreshSqlInsights();
            }
        }
        if (_isApplyingSyncedCursor || !_isEditMode || _loadedDocument is null) return;

        int caret = txt_text_editor.CaretIndex;
        int lineIdx = Math.Max(0, txt_text_editor.GetLineIndexFromCharacterIndex(caret));
        int lineStart = txt_text_editor.GetCharacterIndexFromLineIndex(lineIdx);
        int colIdx = lineStart >= 0 ? Math.Max(0, caret - lineStart) : 0;
        CursorPositionChanged?.Invoke(this, new TextCursorPosition(lineIdx, colIdx, caret, FromEditMode: true));
    }

    private void OnEditorScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        sv_edit_gutter.ScrollToVerticalOffset(e.VerticalOffset);
    }

    private async void OnEditSaveClick(object sender, RoutedEventArgs e) => await SaveAsync();
    private async void OnEditSaveAsClick(object sender, RoutedEventArgs e) => await SaveAsAsync();

    private void OnEditRevertClick(object sender, RoutedEventArgs e)
    {
        if (!_hasUnsavedChanges)
        {
            StatusChanged?.Invoke(this, "No unsaved changes to revert");
            return;
        }

        var confirm = MessageBox.Show(
            Window.GetWindow(this),
            "Discard all unsaved text changes and revert to the last saved version?",
            "Revert Changes",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        _suppressEditorTextChanged = true;
        txt_text_editor.Text = _savedText;
        _suppressEditorTextChanged = false;
        UpdateDirtyState(false);
        UpdateEditorLineNumbers(force: true);
        EditorTextChanged?.Invoke(this, _savedText);
        StatusChanged?.Invoke(this, "Reverted to last saved content");
    }

    private void OnEditUndoClick(object sender, RoutedEventArgs e)
    {
        if (txt_text_editor.CanUndo) txt_text_editor.Undo();
    }

    private void OnEditRedoClick(object sender, RoutedEventArgs e)
    {
        if (txt_text_editor.CanRedo) txt_text_editor.Redo();
    }

    public bool ToggleLineWrap()
    {
        bool next = LineTextWrapping != TextWrapping.Wrap;
        SetLineWrap(next);
        return next;
    }

    public void SetLineWrap(bool wrap)
    {
        _isUpdatingWrap = true;
        try
        {
            LineTextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap;
            ScrollViewer.SetHorizontalScrollBarVisibility(
                lst_text_virtual,
                wrap ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto);

            txt_text_editor.TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap;
            txt_text_editor.HorizontalScrollBarVisibility = wrap ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
            border_edit_gutter.Visibility = wrap ? Visibility.Collapsed : Visibility.Visible;

            btn_text_wrap.IsChecked = wrap;
            btn_edit_wrap.IsChecked = wrap;
        }
        finally
        {
            _isUpdatingWrap = false;
        }

        StatusChanged?.Invoke(this, wrap ? "Word Wrap: ON" : "Word Wrap: OFF");
    }

    private void OnViewWrapChanged(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingWrap) return;
        SetLineWrap(btn_text_wrap.IsChecked == true);
    }

    private void OnEditWrapChanged(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingWrap) return;
        SetLineWrap(btn_edit_wrap.IsChecked == true);
    }

    private void OnEditFindKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            FindNextInEditor();
            e.Handled = true;
        }
    }

    private void OnEditFindNextClick(object sender, RoutedEventArgs e) => FindNextInEditor();

    private bool FindNextInEditor(bool forward = true)
    {
        string query = txt_edit_find.Text;
        if (string.IsNullOrEmpty(query)) return false;

        string text = txt_text_editor.Text;
        StringComparison cmp = chk_edit_match_case.IsChecked == true
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;

        int found;
        if (forward)
        {
            int startPos = txt_text_editor.SelectionStart + txt_text_editor.SelectionLength;
            if (startPos > text.Length) startPos = 0;

            found = text.IndexOf(query, startPos, cmp);
            if (found < 0 && startPos > 0)
            {
                found = text.IndexOf(query, 0, cmp);
            }
        }
        else
        {
            int searchEnd = txt_text_editor.SelectionStart > 0
                ? txt_text_editor.SelectionStart - 1
                : text.Length - 1;
            found = searchEnd >= 0 ? text.LastIndexOf(query, searchEnd, cmp) : -1;
            if (found < 0 && text.Length > 0)
            {
                found = text.LastIndexOf(query, text.Length - 1, cmp);
            }
        }

        if (found >= 0)
        {
            txt_text_editor.Focus();
            txt_text_editor.Select(found, query.Length);
            int lineIdx = txt_text_editor.GetLineIndexFromCharacterIndex(found);
            if (lineIdx >= 0) txt_text_editor.ScrollToLine(lineIdx);
            StatusChanged?.Invoke(this, $"Found '{query}' at line {lineIdx + 1:N0}");
            return true;
        }

        StatusChanged?.Invoke(this, $"'{query}' not found");
        return false;
    }

    private void OnEditReplaceNextClick(object sender, RoutedEventArgs e)
    {
        string find = txt_edit_find.Text;
        if (string.IsNullOrEmpty(find)) return;

        StringComparison cmp = chk_edit_match_case.IsChecked == true
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;

        if (string.Equals(txt_text_editor.SelectedText, find, cmp))
        {
            int pos = txt_text_editor.SelectionStart;
            string replacement = txt_edit_replace.Text ?? string.Empty;
            txt_text_editor.SelectedText = replacement;
            txt_text_editor.Select(pos, replacement.Length);
            FindNextInEditor();
        }
        else if (FindNextInEditor())
        {
            int pos = txt_text_editor.SelectionStart;
            string replacement = txt_edit_replace.Text ?? string.Empty;
            txt_text_editor.SelectedText = replacement;
            txt_text_editor.Select(pos, replacement.Length);
        }
    }

    private void OnEditReplaceAllClick(object sender, RoutedEventArgs e)
    {
        string find = txt_edit_find.Text;
        if (string.IsNullOrEmpty(find)) return;

        var result = _textDocumentService.ReplaceAll(
            txt_text_editor.Text,
            find,
            txt_edit_replace.Text ?? string.Empty,
            chk_edit_match_case.IsChecked == true);

        if (result.ReplacementCount > 0)
        {
            txt_text_editor.Text = result.UpdatedText;
            StatusChanged?.Invoke(this, $"Replaced {result.ReplacementCount:N0} occurrence(s) of '{find}'");
        }
        else
        {
            StatusChanged?.Invoke(this, $"'{find}' not found");
        }
    }

    private async void OnEditorPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.S && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            e.Handled = true;
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                await SaveAsAsync();
            }
            else
            {
                await SaveAsync();
            }
        }
        else if (e.Key == Key.F && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            txt_edit_find.Focus();
            txt_edit_find.SelectAll();
            e.Handled = true;
        }
    }

    private void OnEditorPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            SetZoom(e.Delta > 0 ? _zoom * 1.1 : _zoom / 1.1);
            e.Handled = true;
        }
    }

    private void ApplyEditorZoom()
    {
        double fontSize = Math.Clamp(13.0 * _zoom, 8.0, 32.0);
        txt_text_editor.FontSize = fontSize;
        lbl_edit_line_numbers.FontSize = fontSize;
    }

    private void ConfigureSyntaxSelector(string filePath, bool autoDetectSyntax)
    {
        if (_syntaxHighlighter is null)
        {
            cmb_syntax_lang.ItemsSource = null;
            cmb_syntax_lang.IsEnabled = false;
            SyntaxContext = null;
            _inBlockCommentAtLineStart = null;
            return;
        }

        _isUpdatingSyntaxCombo = true;
        cmb_syntax_lang.ItemsSource = _syntaxHighlighter.SupportedLanguages;
        cmb_syntax_lang.IsEnabled = true;

        SyntaxLanguage selected = autoDetectSyntax
            ? _syntaxHighlighter.DetectLanguage(filePath)
            : _syntaxHighlighter.PlainLanguage;

        cmb_syntax_lang.SelectedItem = selected;
        _isUpdatingSyntaxCombo = false;

        ApplySyntaxLanguage(selected);
    }

    private void OnSyntaxLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingSyntaxCombo || cmb_syntax_lang.SelectedItem is not SyntaxLanguage lang) return;
        ApplySyntaxLanguage(lang);
        StatusChanged?.Invoke(this, $"Syntax highlighting: {lang.DisplayName}");
    }

    private void ApplySyntaxLanguage(SyntaxLanguage language)
    {
        if (_syntaxHighlighter is null)
        {
            SyntaxContext = null;
            _inBlockCommentAtLineStart = null;
            return;
        }

        RebuildBlockCommentStates(language);

        int nextRev = (SyntaxContext?.Revision ?? 0) + 1;
        SyntaxContext = new SyntaxHighlightContext
        {
            Highlighter = _syntaxHighlighter,
            Language = language,
            GetLineStartState = GetBlockCommentStartState,
            Revision = nextRev
        };

        UpdateSqlPanelForLanguage(language);
        RebuildFoldRegions(language);
    }

    private SyntaxLineState GetBlockCommentStartState(int oneBasedLineNumber)
    {
        if (_inBlockCommentAtLineStart is null || oneBasedLineNumber < 1 || oneBasedLineNumber > _inBlockCommentAtLineStart.Length)
        {
            return SyntaxLineState.Initial;
        }

        return new SyntaxLineState(_inBlockCommentAtLineStart[oneBasedLineNumber - 1]);
    }

    private void RebuildBlockCommentStates(SyntaxLanguage language)
    {
        const int maxPrecomputeLines = 50_000;
        if (_source is null ||
            _syntaxHighlighter is null ||
            string.IsNullOrEmpty(language.BlockCommentStart) ||
            language.Id == _syntaxHighlighter.PlainLanguage.Id ||
            _source.LineCount <= 0 ||
            _source.LineCount > maxPrecomputeLines)
        {
            _inBlockCommentAtLineStart = null;
            return;
        }

        int count = _source.LineCount;
        var states = new bool[count];
        var state = SyntaxLineState.Initial;
        for (int lineNum = 1; lineNum <= count; lineNum++)
        {
            states[lineNum - 1] = state.InBlockComment;
            string lineText = _source.GetLine(lineNum).Text;
            _syntaxHighlighter.TokenizeLine(lineText, language, state, out state);
        }
        _inBlockCommentAtLineStart = states;
    }

    private void RefreshVisibleSyntaxTokens()
    {
        for (int i = 0; i < lst_text_virtual.Items.Count; i++)
        {
            if (lst_text_virtual.ItemContainerGenerator.ContainerFromIndex(i) is ListBoxItem item)
            {
                var tb = FindVisualChild<SyntaxHighlightedLineTextBlock>(item);
                tb?.RenderTokens();
            }
        }
    }

    private void SetZoom(double newZoom)
    {
        _zoom = Math.Clamp(newZoom, 0.5, 2.5);
        scale_text.ScaleX = _zoom;
        scale_text.ScaleY = _zoom;
        lbl_text_zoom.Text = $"{_zoom * 100:F0}%";
        ApplyEditorZoom();
    }

    private void OnZoomInClick(object sender, RoutedEventArgs e) => SetZoom(_zoom * 1.15);
    private void OnZoomOutClick(object sender, RoutedEventArgs e) => SetZoom(_zoom / 1.15);
    private void OnZoomResetClick(object sender, RoutedEventArgs e) => SetZoom(1.0);

    private void OnListPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            SetZoom(e.Delta > 0 ? _zoom * 1.1 : _zoom / 1.1);
            e.Handled = true;
        }
    }

    private void OnListPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle)
        {
            _listScrollViewer ??= FindVisualChild<ScrollViewer>(lst_text_virtual);
            if (_listScrollViewer is not null)
            {
                _isPanning = true;
                _panStart = e.GetPosition(lst_text_virtual);
                _panStartH = _listScrollViewer.HorizontalOffset;
                _panStartV = _listScrollViewer.VerticalOffset;
                lst_text_virtual.Cursor = Cursors.ScrollAll;
                lst_text_virtual.CaptureMouse();
                e.Handled = true;
            }
        }
    }

    private void OnListPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isPanning || _listScrollViewer is null) return;
        Point current = e.GetPosition(lst_text_virtual);
        _listScrollViewer.ScrollToHorizontalOffset(_panStartH - (current.X - _panStart.X));
        _listScrollViewer.ScrollToVerticalOffset(_panStartV - (current.Y - _panStart.Y));
    }

    private void OnListPreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle && _isPanning)
        {
            _isPanning = false;
            lst_text_virtual.ReleaseMouseCapture();
            lst_text_virtual.Cursor = Cursors.Arrow;
            e.Handled = true;
        }
    }

    private void OnListPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isEditMode || !ClickToCopyEnabled || _clipboard is null) return;
        if (e.OriginalSource is not DependencyObject dep) return;

        
        var item = FindVisualParent<ListBoxItem>(dep);
        if (item?.DataContext is TextLine line)
        {
            _clipboard.SetText(line.Text);
            StatusChanged?.Invoke(this, $"Copied line {line.LineNumber:N0}");
        }
        
    }

    private void OnLineItemLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is ListBoxItem item)
        {
            ApplyHighlightToItem(item);
            ApplyFoldStateToItem(item);
        }
    }

    private void ApplyHighlightToItem(ListBoxItem item)
    {
        if (item.DataContext is not TextLine line) return;

        if (_attentionLines.Contains(line.LineNumber))
        {
            AttentionLineComparisonStatus status = AttentionLineComparisonStatus.NoSource;
            if (_attentionSummary is not null &&
                _attentionSummary.LineStatuses.TryGetValue(line.LineNumber, out var resolved))
            {
                status = resolved;
            }

            (string bgKey, string borderKey, string tooltip) = status switch
            {
                AttentionLineComparisonStatus.Match => (
                    "AttentionLineMatchBgBrush",
                    "AttentionLineMatchBorderBrush",
                    $"Attention Line {line.LineNumber}: Matches source"),
                AttentionLineComparisonStatus.Different => (
                    "AttentionLineDiffBgBrush",
                    "AttentionLineDiffBorderBrush",
                    $"Attention Line {line.LineNumber}: Differs from source — Shift+V to Paste, Shift+I to Insert"),
                AttentionLineComparisonStatus.IsSource => (
                    "AttentionLineBgBrush",
                    "AttentionLineBorderBrush",
                    $"Attention Line {line.LineNumber}: Source file"),
                AttentionLineComparisonStatus.MissingInSource => (
                    "HighlightBgBrush",
                    "HighlightBorderBrush",
                    $"Attention Line {line.LineNumber}: Line missing in source file"),
                _ => (
                    "AttentionLineBgBrush",
                    "AttentionLineBorderBrush",
                    $"Attention Line {line.LineNumber}: No source file set")
            };

            if (TryFindResource(bgKey) is Brush attnBg)
            {
                item.Background = attnBg;
            }
            if (TryFindResource(borderKey) is Brush attnBorder)
            {
                item.BorderBrush = attnBorder;
                item.BorderThickness = new Thickness(3, 0, 0, 0);
            }
            item.ToolTip = tooltip;
            return;
        }

        item.ClearValue(Control.BorderBrushProperty);
        item.ClearValue(Control.BorderThicknessProperty);
        item.ClearValue(FrameworkElement.ToolTipProperty);

        Brush? highlightBrush = TryFindResource("HighlightBgBrush") as Brush;
        if (_highlightedLines.Contains(line.LineNumber) && highlightBrush is not null)
        {
            item.Background = highlightBrush;
        }
        else
        {
            item.ClearValue(Control.BackgroundProperty);
        }
    }

    private void RefreshVisibleHighlights()
    {
        for (int i = 0; i < lst_text_virtual.Items.Count; i++)
        {
            if (lst_text_virtual.ItemContainerGenerator.ContainerFromIndex(i) is ListBoxItem item)
            {
                ApplyHighlightToItem(item);
            }
        }
    }

    private void OnToggleHighlightLinesClick(object sender, RoutedEventArgs e) => ToggleHighlightSelectedLines();

    private void ToggleHighlightSelectedLines()
    {
        var selected = lst_text_virtual.SelectedItems.OfType<TextLine>().Select(l => l.LineNumber).Distinct().ToList();
        if (selected.Count == 0) return;

        bool allHighlighted = selected.All(n => _highlightedLines.Contains(n));
        foreach (int lineNum in selected)
        {
            if (allHighlighted) _highlightedLines.Remove(lineNum);
            else _highlightedLines.Add(lineNum);
        }

        _onHighlightsChanged?.Invoke([.. _highlightedLines]);
        RefreshVisibleHighlights();
        StatusChanged?.Invoke(this, allHighlighted
            ? $"Removed highlight from {selected.Count} line(s)"
            : $"Highlighted {selected.Count} line(s)");
    }

    private void OnClearHighlightsClick(object sender, RoutedEventArgs e)
    {
        _highlightedLines.Clear();
        _onHighlightsChanged?.Invoke([]);
        RefreshVisibleHighlights();
        StatusChanged?.Invoke(this, "Cleared line highlights");
    }

    private async void OnCopyFullClick(object sender, RoutedEventArgs e)
    {
        if (_source is null || _clipboard is null) return;
        string full = await _source.GetFullTextAsync();
        _clipboard.SetText(full);
        StatusChanged?.Invoke(this, $"Copied full content ({_source.LineCount:N0} lines)");
    }

    private void OnCopySelectedClick(object sender, RoutedEventArgs e) => CopySelectedLines();

    private void CopySelectedLines()
    {
        if (_clipboard is null || lst_text_virtual.SelectedItems.Count == 0)
        {
            StatusChanged?.Invoke(this, "No lines selected");
            return;
        }

        var selected = lst_text_virtual.SelectedItems
            .OfType<TextLine>()
            .OrderBy(l => l.LineNumber)
            .ToList();

        var sb = new StringBuilder();
        for (int i = 0; i < selected.Count; i++)
        {
            if (i > 0) sb.AppendLine();
            sb.Append(selected[i].Text);
        }

        _clipboard.SetText(sb.ToString());
        StatusChanged?.Invoke(this, $"Copied {selected.Count:N0} selected line(s)");
    }

    private async void OnCopyRangeClick(object sender, RoutedEventArgs e)
    {
        if (_source is null || _clipboard is null) return;
        if (!int.TryParse(txt_range_start.Text, out int start) || !int.TryParse(txt_range_end.Text, out int end))
        {
            StatusChanged?.Invoke(this, "Invalid line range numbers");
            return;
        }

        var range = new TextSelectionRange(start, end);
        string text = await _source.GetRangeTextAsync(range);
        _clipboard.SetText(text);
        StatusChanged?.Invoke(this, $"Copied lines {Math.Min(start, end):N0}–{Math.Max(start, end):N0}");
    }

    private void OnGoToLineClick(object sender, RoutedEventArgs e)
    {
        if (_source is null) return;
        if (!int.TryParse(txt_goto_line.Text, out int line) || line < 1 || line > _source.LineCount)
        {
            StatusChanged?.Invoke(this, $"Line must be between 1 and {_source.LineCount:N0}");
            return;
        }

        EnsureLineUnfolded(line);
        int itemIndex = _currentLineList is not null
            ? _currentLineList.IndexOfLineNumber(line)
            : line - 1;
        if (itemIndex < 0 || itemIndex >= lst_text_virtual.Items.Count)
        {
            StatusChanged?.Invoke(this, $"Line {line:N0} is hidden by the active search filter");
            return;
        }

        lst_text_virtual.SelectedIndex = itemIndex;
        lst_text_virtual.ScrollIntoView(lst_text_virtual.Items[itemIndex]);
        StatusChanged?.Invoke(this, $"Jumped to line {line:N0}");
    }

    /// <summary>
    /// Focuses the search input (F3) and selects any existing query.
    /// </summary>
    public void ActivateSearch()
    {
        if (_isEditMode)
        {
            txt_edit_find.Focus();
            txt_edit_find.SelectAll();
            return;
        }

        txt_text_search.Focus();
        txt_text_search.SelectAll();
    }

    /// <summary>
    /// Navigates to the next (F5) or previous (Shift+F5) search match.
    /// </summary>
    public void NavigateSearch(bool forward = true) => _ = NavigateSearchAsync(forward);

    private async Task NavigateSearchAsync(bool forward)
    {
        if (_isEditMode)
        {
            FindNextInEditor(forward);
            return;
        }

        if (_source is null) return;
        string query = txt_text_search.Text;
        if (string.IsNullOrEmpty(query))
        {
            ActivateSearch();
            return;
        }

        StringComparison comparison = GetSearchComparison();
        SearchFilterMode filterMode = GetSelectedFilterMode();
        bool multiMatch = IsMultiMatchEnabled();
        SearchMatchLogic matchLogic = GetSelectedMatchLogic();
        if (!string.Equals(query, _activeSearchQuery, StringComparison.Ordinal) ||
            comparison != _activeSearchComparison ||
            filterMode != _activeFilterMode ||
            multiMatch != _activeMultiMatch ||
            matchLogic != _activeMatchLogic)
        {
            bool completed = await ExecuteSearchAsync(jumpToFirst: false);
            if (!completed) return;
        }

        if (_activeFilterMode == SearchFilterMode.ExcludeOnly)
        {
            int visibleCount = _currentLineList?.Count ?? _source.LineCount;
            StatusChanged?.Invoke(this, $"Matched lines are excluded by filter — showing {visibleCount:N0} of {_source.LineCount:N0} lines");
            return;
        }

        if (_searchMatches.Count == 0)
        {
            StatusChanged?.Invoke(this, $"'{query}' not found");
            return;
        }

        _currentMatchIndex = TextSearchService.GetNextMatchIndex(_currentMatchIndex, _searchMatches.Count, forward);
        NavigateToCurrentMatch();
    }

    private StringComparison GetSearchComparison()
        => chk_text_match_case.IsChecked == true
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;

    private bool IsMultiMatchEnabled() => chk_text_multi_match?.IsChecked == true;

    private SearchMatchLogic GetSelectedMatchLogic()
    {
        if (cmb_text_match_logic?.SelectedItem is ComboBoxItem item && item.Tag is string tag && tag == "All")
        {
            return SearchMatchLogic.All;
        }
        return SearchMatchLogic.Any;
    }

    private SearchFilterMode GetSelectedFilterMode()
    {
        if (cmb_text_search_filter_mode?.SelectedItem is ComboBoxItem item && item.Tag is string tag)
        {
            return tag switch
            {
                "IncludeOnly" => SearchFilterMode.IncludeOnly,
                "ExcludeOnly" => SearchFilterMode.ExcludeOnly,
                _ => SearchFilterMode.All
            };
        }

        return SearchFilterMode.All;
    }

    private async Task<bool> ExecuteSearchAsync(bool jumpToFirst)
    {
        ILineIndexedFileSource? source = _source;
        if (source is null) return false;

        string query = txt_text_search.Text;
        StringComparison comparison = GetSearchComparison();
        SearchFilterMode filterMode = GetSelectedFilterMode();
        bool multiMatch = IsMultiMatchEnabled();
        SearchMatchLogic matchLogic = GetSelectedMatchLogic();
        IReadOnlyList<string> terms = TextSearchService.ParseSearchTerms(query, multiMatch, comparison);

        if (terms.Count == 0)
        {
            ClearSearchState();
            return true;
        }

        badge_text_search_count.Visibility = Visibility.Visible;
        btn_text_search_clear.Visibility = Visibility.Visible;
        lbl_text_search_count.Text = "…";

        var (completed, searchResult) = await _searchRunner.RunAsync(token =>
        {
            using var activity = ViewerTelemetry.Source.StartActivity("TextSearch");
            activity?.SetTag("query.length", query.Length);
            activity?.SetTag("query.term_count", terms.Count);
            activity?.SetTag("match_case", comparison == StringComparison.Ordinal);
            activity?.SetTag("multi_match", multiMatch);
            activity?.SetTag("match_logic", matchLogic.ToString());
            activity?.SetTag("filter_mode", filterMode.ToString());

            TextSearchResult result = TextSearchService.ExecuteSearch(
                source,
                terms,
                filterMode,
                matchLogic,
                comparison,
                cancellationToken: token);

            activity?.SetTag("match.count", result.Matches.Count);
            return result;
        });

        if (!completed || searchResult is null || !ReferenceEquals(_source, source))
        {
            return false;
        }

        _activeSearchQuery = query;
        _activeSearchTerms = terms;
        _activeSearchComparison = comparison;
        _activeFilterMode = filterMode;
        _activeMultiMatch = multiMatch;
        _activeMatchLogic = matchLogic;
        _searchMatches = searchResult.Matches;
        _currentMatchIndex = jumpToFirst && filterMode != SearchFilterMode.ExcludeOnly && _searchMatches.Count > 0 ? 0 : -1;

        ApplyTextLineFilter(source, filterMode, searchResult.FilteredLineNumbers);

        UpdateSearchVisuals();

        if (filterMode != SearchFilterMode.All)
        {
            int visibleCount = _currentLineList?.Count ?? source.LineCount;
            string modeLabel = filterMode == SearchFilterMode.IncludeOnly ? "Included" : "Excluded";
            StatusChanged?.Invoke(
                this,
                $"{modeLabel} lines matching '{query}' — showing {visibleCount:N0} of {source.LineCount:N0} lines");
            if (jumpToFirst && filterMode == SearchFilterMode.IncludeOnly && _searchMatches.Count > 0)
            {
                NavigateToCurrentMatch();
            }
            return true;
        }

        if (_searchMatches.Count == 0)
        {
            StatusChanged?.Invoke(this, $"'{query}' not found");
            return true;
        }

        if (jumpToFirst)
        {
            NavigateToCurrentMatch();
        }
        else
        {
            string capNote = _searchMatches.Count >= TextSearchService.DefaultMaxMatches ? "+" : string.Empty;
            StatusChanged?.Invoke(this, $"Found {_searchMatches.Count:N0}{capNote} match(es) for '{query}' — press F5 to navigate");
        }

        return true;
    }

    private void ApplyTextLineFilter(ILineIndexedFileSource source, SearchFilterMode filterMode, int[]? filteredLines)
    {
        _searchFilteredLineNumbers = filterMode == SearchFilterMode.All ? null : filteredLines;
        RebuildVisibleLineList(source);
    }

    private void NavigateToCurrentMatch()
    {
        if (_currentMatchIndex < 0 || _currentMatchIndex >= _searchMatches.Count) return;

        var match = _searchMatches[_currentMatchIndex];
        EnsureLineUnfolded(match.LineNumber);
        UpdateSearchVisuals();

        int itemIndex = _currentLineList is not null
            ? _currentLineList.IndexOfLineNumber(match.LineNumber)
            : match.LineNumber - 1;
        if (itemIndex >= 0 && itemIndex < lst_text_virtual.Items.Count)
        {
            lst_text_virtual.SelectedIndex = itemIndex;
            lst_text_virtual.ScrollIntoView(lst_text_virtual.Items[itemIndex]);
        }

        string capNote = _searchMatches.Count >= TextSearchService.DefaultMaxMatches ? "+" : string.Empty;
        StatusChanged?.Invoke(
            this,
            $"Match {_currentMatchIndex + 1:N0} of {_searchMatches.Count:N0}{capNote} for '{_activeSearchQuery}' (Line {match.LineNumber:N0}, Col {match.Start + 1:N0})");
    }

    private void UpdateSearchVisuals()
    {
        bool hasQuery = !string.IsNullOrEmpty(_activeSearchQuery);
        badge_text_search_count.Visibility = hasQuery ? Visibility.Visible : Visibility.Collapsed;
        btn_text_search_clear.Visibility = hasQuery ? Visibility.Visible : Visibility.Collapsed;

        if (!hasQuery)
        {
            lbl_text_search_count.Text = "0/0";
            SearchContext = null;
            RefreshVisibleSyntaxTokens();
            return;
        }

        if (_activeFilterMode != SearchFilterMode.All && _source is not null)
        {
            int visibleCount = _currentLineList?.Count ?? _source.LineCount;
            lbl_text_search_count.Text = $"{visibleCount:N0}/{_source.LineCount:N0} lines";
        }
        else
        {
            string capNote = _searchMatches.Count >= TextSearchService.DefaultMaxMatches ? "+" : string.Empty;
            lbl_text_search_count.Text = _searchMatches.Count == 0
                ? "0/0"
                : _currentMatchIndex >= 0
                    ? $"{_currentMatchIndex + 1}/{_searchMatches.Count}{capNote}"
                    : $"{_searchMatches.Count}{capNote}";
        }

        int activeLine = 0;
        int activeStart = -1;
        if (_activeFilterMode != SearchFilterMode.ExcludeOnly &&
            _currentMatchIndex >= 0 && _currentMatchIndex < _searchMatches.Count)
        {
            activeLine = _searchMatches[_currentMatchIndex].LineNumber;
            activeStart = _searchMatches[_currentMatchIndex].Start;
        }

        int nextRev = (SearchContext?.Revision ?? 0) + 1;
        SearchContext = new SearchHighlightContext
        {
            Query = _activeSearchQuery,
            Queries = _activeSearchTerms,
            Comparison = _activeSearchComparison,
            ActiveLineNumber = activeLine,
            ActiveMatchStart = activeStart,
            Revision = nextRev
        };

        RefreshVisibleSyntaxTokens();
    }

    private void ClearSearchState()
    {
        _searchRunner.Cancel();
        _searchMatches = [];
        _currentMatchIndex = -1;
        _activeSearchQuery = string.Empty;
        _activeSearchTerms = [];
        _activeFilterMode = SearchFilterMode.All;
        _searchFilteredLineNumbers = null;
        if (_source is not null)
        {
            RebuildVisibleLineList(_source);
        }
        UpdateSearchVisuals();
    }

    private void ResetSearchState()
    {
        _isResettingSearch = true;
        try
        {
            txt_text_search.Text = string.Empty;
            if (cmb_text_search_filter_mode is not null)
            {
                cmb_text_search_filter_mode.SelectedIndex = 0;
            }
            if (chk_text_multi_match is not null)
            {
                chk_text_multi_match.IsChecked = false;
            }
            if (cmb_text_match_logic is not null)
            {
                cmb_text_match_logic.SelectedIndex = 0;
                cmb_text_match_logic.Visibility = Visibility.Collapsed;
            }
        }
        finally
        {
            _isResettingSearch = false;
        }
        ClearSearchState();
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isResettingSearch || _source is null) return;
        _ = ExecuteSearchAsync(jumpToFirst: false);
    }

    private void OnSearchMatchCaseChanged(object sender, RoutedEventArgs e)
    {
        if (_isResettingSearch || _source is null || string.IsNullOrEmpty(txt_text_search.Text)) return;
        _ = ExecuteSearchAsync(jumpToFirst: false);
    }

    private void OnSearchMultiMatchChanged(object sender, RoutedEventArgs e)
    {
        if (cmb_text_match_logic is not null)
        {
            cmb_text_match_logic.Visibility = IsMultiMatchEnabled() ? Visibility.Visible : Visibility.Collapsed;
        }
        if (_isResettingSearch || _source is null || string.IsNullOrEmpty(txt_text_search.Text)) return;
        _ = ExecuteSearchAsync(jumpToFirst: false);
    }

    private void OnSearchMatchLogicChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isResettingSearch || _source is null || string.IsNullOrEmpty(txt_text_search.Text)) return;
        _ = ExecuteSearchAsync(jumpToFirst: false);
    }

    private void OnSearchFilterModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isResettingSearch || _source is null || string.IsNullOrEmpty(txt_text_search.Text)) return;
        _ = ExecuteSearchAsync(jumpToFirst: false);
    }

    private void OnSearchBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            NavigateSearch(forward: !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            ResetSearchState();
            lst_text_virtual.Focus();
            e.Handled = true;
        }
    }

    private void OnFindNextClick(object sender, RoutedEventArgs e) => NavigateSearch(forward: true);
    private void OnFindPrevClick(object sender, RoutedEventArgs e) => NavigateSearch(forward: false);

    private void OnClearSearchClick(object sender, RoutedEventArgs e)
    {
        ResetSearchState();
        lst_text_virtual.Focus();
        StatusChanged?.Invoke(this, "Search cleared");
    }

    private void OnListKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.C && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            CopySelectedLines();
            e.Handled = true;
        }
        else if (e.Key == Key.H && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            ToggleHighlightSelectedLines();
            e.Handled = true;
        }
        else if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Shift)
        {
            _ = ApplyAttentionLinesAsync(AttentionLineApplyMode.Paste);
            e.Handled = true;
        }
        else if (e.Key == Key.I && Keyboard.Modifiers == ModifierKeys.Shift)
        {
            _ = ApplyAttentionLinesAsync(AttentionLineApplyMode.Insert);
            e.Handled = true;
        }
    }

    private void OnListSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_source is null) return;
        var stats = _source.GetCacheStats();
        StatusChanged?.Invoke(this, $"Selected {lst_text_virtual.SelectedItems.Count:N0} line(s) | Cache: {stats.CachedPages}/{stats.Capacity} pages ({stats.HitRate:P0} hit)");

        if (_isEditMode) return;
        TextLine? activeLine = lst_text_virtual.SelectedItem as TextLine
            ?? lst_text_virtual.SelectedItems.OfType<TextLine>().FirstOrDefault();

        if (IsSqlLanguageActive() && _isSqlPanelExpanded)
        {
            RefreshSqlInsights();
        }

        if (_isApplyingSyncedCursor) return;
        if (activeLine is not null)
        {
            CursorPositionChanged?.Invoke(
                this,
                new TextCursorPosition(Math.Max(0, activeLine.LineNumber - 1), 0, 0, FromEditMode: false));
        }
    }

    public TextCursorPosition? GetCurrentCursorPosition()
    {
        if (_isEditMode)
        {
            if (_loadedDocument is null) return null;
            int caret = txt_text_editor.CaretIndex;
            int lineIdx = Math.Max(0, txt_text_editor.GetLineIndexFromCharacterIndex(caret));
            int lineStart = txt_text_editor.GetCharacterIndexFromLineIndex(lineIdx);
            int colIdx = lineStart >= 0 ? Math.Max(0, caret - lineStart) : 0;
            return new TextCursorPosition(lineIdx, colIdx, caret, FromEditMode: true);
        }

        if (_source is null) return null;
        TextLine? activeLine = lst_text_virtual.SelectedItem as TextLine
            ?? lst_text_virtual.SelectedItems.OfType<TextLine>().FirstOrDefault();
        if (activeLine is null) return null;
        return new TextCursorPosition(Math.Max(0, activeLine.LineNumber - 1), 0, 0, FromEditMode: false);
    }

    public void ApplySyncedCursorPosition(TextCursorPosition position, bool scrollIntoView = true)
    {
        _isApplyingSyncedCursor = true;
        try
        {
            if (_isEditMode)
            {
                int targetCaret = TextSyncCoordinator.ComputeTargetCaretIndex(
                    txt_text_editor.Text,
                    position.LineIndex,
                    position.ColumnIndex);
                txt_text_editor.Select(targetCaret, 0);
                if (scrollIntoView)
                {
                    int targetLine = txt_text_editor.GetLineIndexFromCharacterIndex(targetCaret);
                    if (targetLine >= 0)
                    {
                        txt_text_editor.ScrollToLine(targetLine);
                    }
                }
                UpdateEditorCaretStatus();
                return;
            }

            if (_source is null || _source.LineCount <= 0) return;
            int targetLineIndex = TextSyncCoordinator.ComputeTargetLineIndex(_source.LineCount, position.LineIndex);
            if (targetLineIndex < 0) return;

            int targetOneBasedLine = targetLineIndex + 1;
            int itemIndex = _currentLineList is not null
                ? _currentLineList.IndexOfLineNumber(targetOneBasedLine)
                : targetLineIndex;
            if (itemIndex < 0 || itemIndex >= lst_text_virtual.Items.Count) return;

            lst_text_virtual.SelectedIndex = itemIndex;
            if (scrollIntoView)
            {
                lst_text_virtual.ScrollIntoView(lst_text_virtual.Items[itemIndex]);
            }
        }
        finally
        {
            _isApplyingSyncedCursor = false;
        }
    }

    private static T? FindVisualParent<T>(DependencyObject child) where T : DependencyObject =>
        VisualTreeSearch.FindVisualParent<T>(child);

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject =>
        VisualTreeSearch.FindVisualChild<T>(parent);

    // --- Collapsible SQL Side Panel ---

    private bool IsSqlLanguageActive() =>
        string.Equals(SyntaxContext?.Language.Id, "sql", StringComparison.OrdinalIgnoreCase);

    private void UpdateSqlPanelForLanguage(SyntaxLanguage language)
    {
        bool isSql = string.Equals(language.Id, "sql", StringComparison.OrdinalIgnoreCase);
        if (isSql)
        {
            btn_sql_panel_toggle.Visibility = Visibility.Visible;
            _isUpdatingSqlToggle = true;
            btn_sql_panel_toggle.IsChecked = _isSqlPanelExpanded;
            _isUpdatingSqlToggle = false;
            SetSqlPanelVisible(_isSqlPanelExpanded);
            if (_isSqlPanelExpanded)
            {
                RefreshSqlInsights(force: true);
            }
            else
            {
                ClearSqlInsights();
            }
        }
        else
        {
            btn_sql_panel_toggle.Visibility = Visibility.Collapsed;
            SetSqlPanelVisible(false);
            ClearSqlInsights();
        }
    }

    private void ClearSqlInsights()
    {
        _sqlInsights = SqlQueryInsights.Empty;
        _sqlInputTruncated = false;
        _activeSqlLineNumber = 0;
        _lastSqlEditorLineIndex = -1;
        ic_sql_select_pairs.ItemsSource = null;
        ic_sql_insert_pairs.ItemsSource = null;
        ic_sql_where_pairs.ItemsSource = null;
        lbl_sql_select_header.Visibility = Visibility.Collapsed;
        lbl_sql_insert_header.Visibility = Visibility.Collapsed;
        lbl_sql_where_header.Visibility = Visibility.Collapsed;
        lbl_sql_count.Text = "0";
        badge_sql_count.ToolTip = null;
        lbl_sql_empty.Visibility = Visibility.Collapsed;
    }

    private void SetSqlPanelVisible(bool visible)
    {
        if (visible)
        {
            panel_sql_side.Visibility = Visibility.Visible;
            splitter_sql_panel.Visibility = Visibility.Visible;
            col_sql_splitter.Width = new GridLength(4);
            col_sql_panel.Width = new GridLength(_sqlPanelWidth);
        }
        else
        {
            if (panel_sql_side.Visibility == Visibility.Visible && col_sql_panel.ActualWidth > 120)
            {
                _sqlPanelWidth = col_sql_panel.ActualWidth;
            }
            panel_sql_side.Visibility = Visibility.Collapsed;
            splitter_sql_panel.Visibility = Visibility.Collapsed;
            col_sql_splitter.Width = new GridLength(0);
            col_sql_panel.Width = new GridLength(0);
        }
    }

    private void OnSqlPanelToggled(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingSqlToggle) return;
        _isSqlPanelExpanded = btn_sql_panel_toggle.IsChecked == true;
        SetSqlPanelVisible(_isSqlPanelExpanded);
        if (_isSqlPanelExpanded)
        {
            RefreshSqlInsights();
        }
        else
        {
            ClearSqlInsights();
        }
        StatusChanged?.Invoke(this, _isSqlPanelExpanded ? "SQL Fields panel expanded" : "SQL Fields panel collapsed");
    }

    private void OnSqlPanelCollapseClick(object sender, RoutedEventArgs e)
    {
        btn_sql_panel_toggle.IsChecked = false;
    }

    private void RefreshSqlInsights(bool force = false)
    {
        if (!IsSqlLanguageActive() || !_isSqlPanelExpanded)
        {
            ClearSqlInsights();
            return;
        }

        string lineText;
        int lineNumber;

        if (_isEditMode)
        {
            int lineIdx = Math.Max(0, txt_text_editor.GetLineIndexFromCharacterIndex(txt_text_editor.CaretIndex));
            if (!force && lineIdx == _lastSqlEditorLineIndex)
            {
                return;
            }
            _lastSqlEditorLineIndex = lineIdx;
            lineNumber = lineIdx + 1;
            lineText = lineIdx < txt_text_editor.LineCount
                ? txt_text_editor.GetLineText(lineIdx)
                : string.Empty;
        }
        else
        {
            _lastSqlEditorLineIndex = -1;
            TextLine? activeLine = lst_text_virtual.SelectedItem as TextLine
                ?? lst_text_virtual.SelectedItems.OfType<TextLine>().FirstOrDefault();

            if (activeLine is null)
            {
                _sqlInsights = SqlQueryInsights.Empty;
                _sqlInputTruncated = false;
                _activeSqlLineNumber = 0;
                ApplySqlFilter();
                return;
            }

            lineNumber = activeLine.LineNumber;
            lineText = activeLine.Text ?? string.Empty;
        }

        _activeSqlLineNumber = lineNumber;
        _sqlInputTruncated = lineText.Length > MaxSqlPreviewChars;
        string boundedLine = _sqlInputTruncated
            ? lineText[..MaxSqlPreviewChars]
            : lineText;

        SqlQueryInsights raw = _sqlQueryAnalyzer.Analyze(boundedLine);
        _sqlInsights = RemapSqlLineNumber(raw, lineNumber);
        ApplySqlFilter();
    }

    private static SqlQueryInsights RemapSqlLineNumber(SqlQueryInsights insights, int lineNumber)
    {
        if (insights.TotalCount == 0 || lineNumber <= 1)
        {
            return insights;
        }

        static IReadOnlyList<SqlFieldValuePair> RemapList(IReadOnlyList<SqlFieldValuePair> pairs, int line) =>
            pairs.Count == 0 ? pairs : pairs.Select(p => p with { LineNumber = line }).ToList();

        return new SqlQueryInsights(
            RemapList(insights.SelectPairs, lineNumber),
            RemapList(insights.WherePairs, lineNumber),
            RemapList(insights.InsertPairsList, lineNumber),
            insights.IsTruncated);
    }

    private void ApplySqlFilter()
    {
        string filter = txt_sql_filter.Text.Trim();
        bool hasFilter = !string.IsNullOrEmpty(filter);

        IReadOnlyList<SqlFieldValuePair> selectList = hasFilter
            ? _sqlInsights.SelectPairs.Where(p => MatchesSqlFilter(p, filter)).ToList()
            : _sqlInsights.SelectPairs;

        IReadOnlyList<SqlFieldValuePair> insertList = hasFilter
            ? _sqlInsights.InsertPairsList.Where(p => MatchesSqlFilter(p, filter)).ToList()
            : _sqlInsights.InsertPairsList;

        IReadOnlyList<SqlFieldValuePair> whereList = hasFilter
            ? _sqlInsights.WherePairs.Where(p => MatchesSqlFilter(p, filter)).ToList()
            : _sqlInsights.WherePairs;

        ic_sql_select_pairs.ItemsSource = selectList;
        ic_sql_insert_pairs.ItemsSource = insertList;
        ic_sql_where_pairs.ItemsSource = whereList;

        lbl_sql_select_header.Text = $"SELECT ({selectList.Count})";
        lbl_sql_select_header.Visibility = selectList.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        lbl_sql_insert_header.Text = $"INSERT ({insertList.Count})";
        lbl_sql_insert_header.Visibility = insertList.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        lbl_sql_where_header.Text = $"WHERE ({whereList.Count})";
        lbl_sql_where_header.Visibility = whereList.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        int total = selectList.Count + insertList.Count + whereList.Count;
        bool isTruncated = _sqlInputTruncated || _sqlInsights.IsTruncated;
        lbl_sql_count.Text = isTruncated ? $"{total}+" : total.ToString();
        badge_sql_count.ToolTip = isTruncated
            ? $"Showing a bounded preview for line {_activeSqlLineNumber:N0} (up to {MaxSqlPreviewChars / 1000:N0} KB and {SqlQueryAnalyzer.MaxPairsPerClause:N0} items per clause)."
            : _activeSqlLineNumber > 0
                ? $"Parsed from line {_activeSqlLineNumber:N0}"
                : null;

        if (total == 0)
        {
            lbl_sql_empty.Text = _activeSqlLineNumber <= 0
                ? "Select a line to inspect SQL fields."
                : $"No SELECT, INSERT, or WHERE fields found on line {_activeSqlLineNumber:N0}.";
            lbl_sql_empty.Visibility = Visibility.Visible;
        }
        else
        {
            lbl_sql_empty.Visibility = Visibility.Collapsed;
        }
    }

    private static bool MatchesSqlFilter(SqlFieldValuePair pair, string filter) =>
        pair.Key.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
        pair.DisplayValue.Contains(filter, StringComparison.OrdinalIgnoreCase);

    private void OnSqlFilterTextChanged(object sender, TextChangedEventArgs e)
    {
        ApplySqlFilter();
    }

    private void OnSqlCopyAllClick(object sender, RoutedEventArgs e)
    {
        if (_clipboard is null || _sqlInsights.TotalCount == 0) return;

        var sb = new StringBuilder();
        if (_sqlInsights.SelectPairs.Count > 0)
        {
            sb.AppendLine("[SELECT]");
            foreach (var p in _sqlInsights.SelectPairs)
            {
                sb.AppendLine($"{p.Key} = {p.DisplayValue}");
            }
        }
        if (_sqlInsights.InsertPairsList.Count > 0)
        {
            if (sb.Length > 0) sb.AppendLine();
            sb.AppendLine("[INSERT]");
            foreach (var p in _sqlInsights.InsertPairsList)
            {
                sb.AppendLine($"{p.Key} = {p.DisplayValue}");
            }
        }
        if (_sqlInsights.WherePairs.Count > 0)
        {
            if (sb.Length > 0) sb.AppendLine();
            sb.AppendLine("[WHERE]");
            foreach (var p in _sqlInsights.WherePairs)
            {
                sb.AppendLine($"{p.Key} = {p.DisplayValue}");
            }
        }

        _clipboard.SetText(sb.ToString().TrimEnd());
        StatusChanged?.Invoke(this, $"Copied {_sqlInsights.TotalCount} SQL field/value pair(s)");
    }

    private void OnSqlPairRowClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: SqlFieldValuePair pair })
        {
            JumpToSqlLine(pair.LineNumber);
        }
    }

    private void OnSqlPairCopyClick(object sender, RoutedEventArgs e)
    {
        if (_clipboard is not null && sender is MenuItem { DataContext: SqlFieldValuePair pair })
        {
            _clipboard.SetText($"{pair.Key} = {pair.DisplayValue}");
            StatusChanged?.Invoke(this, $"Copied: {pair.Key} = {pair.DisplayValue}");
        }
    }

    private void OnSqlPairCopyValueClick(object sender, RoutedEventArgs e)
    {
        if (_clipboard is not null && sender is MenuItem { DataContext: SqlFieldValuePair pair })
        {
            _clipboard.SetText(pair.DisplayValue);
            StatusChanged?.Invoke(this, $"Copied value: {pair.DisplayValue}");
        }
    }

    private void OnSqlPairGoToLineClick(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: SqlFieldValuePair pair })
        {
            JumpToSqlLine(pair.LineNumber);
        }
    }

    private void JumpToSqlLine(int oneBasedLine)
    {
        if (_isEditMode)
        {
            int lineIdx = Math.Clamp(oneBasedLine - 1, 0, Math.Max(0, txt_text_editor.LineCount - 1));
            txt_text_editor.Focus();
            txt_text_editor.ScrollToLine(lineIdx);
            int charIndex = txt_text_editor.GetCharacterIndexFromLineIndex(lineIdx);
            if (charIndex >= 0)
            {
                int len = txt_text_editor.GetLineLength(lineIdx);
                txt_text_editor.Select(charIndex, Math.Max(0, len));
            }
            StatusChanged?.Invoke(this, $"Jumped to line {oneBasedLine:N0}");
            return;
        }

        if (_source is null || _source.LineCount == 0) return;
        int clamped = Math.Clamp(oneBasedLine, 1, _source.LineCount);
        int itemIndex = _currentLineList is not null
            ? _currentLineList.IndexOfLineNumber(clamped)
            : clamped - 1;
        if (itemIndex < 0 || itemIndex >= lst_text_virtual.Items.Count)
        {
            StatusChanged?.Invoke(this, $"Line {clamped:N0} is hidden by the active search filter");
            return;
        }
        lst_text_virtual.SelectedIndex = itemIndex;
        lst_text_virtual.ScrollIntoView(lst_text_virtual.Items[itemIndex]);
        StatusChanged?.Invoke(this, $"Jumped to line {clamped:N0}");
    }

    // --- Attention Lines (shared across files with the same name) ---

    public void ReloadAttentionConfig()
    {
        if (_source is null || _appDataStore is null)
        {
            _attentionConfig = new TextAttentionConfig();
            _attentionLines.Clear();
            _attentionSourceLines.Clear();
            _attentionSummary = null;
            _resolvedAttentionSourcePath = null;
            UpdateAttentionBadge();
            RefreshVisibleHighlights();
            return;
        }

        string fileNameKey = TextAttentionService.GetFileNameKey(_source.FilePath);
        _attentionConfig = _appDataStore.GetTextAttentionConfig(fileNameKey);
        _attentionLines.Clear();
        foreach (int lineNum in _attentionConfig.AttentionLines)
        {
            if (lineNum > 0) _attentionLines.Add(lineNum);
        }

        RebuildAttentionComparisonSnapshot();
        UpdateAttentionBadge();
        RefreshVisibleHighlights();
    }

    private void RebuildAttentionComparisonSnapshot()
    {
        _attentionSourceLines = [];
        _resolvedAttentionSourcePath = null;
        _attentionSummary = null;

        if (_source is null || _attentionLines.Count == 0)
        {
            return;
        }

        string currentPath = Path.GetFullPath(_source.FilePath);
        string fileNameKey = TextAttentionService.GetFileNameKey(currentPath);

        string? configuredSource = !string.IsNullOrWhiteSpace(_attentionConfig.SourceFilePath)
            ? Path.GetFullPath(_attentionConfig.SourceFilePath)
            : null;

        bool isCurrentSource = configuredSource is not null &&
            string.Equals(configuredSource, currentPath, StringComparison.OrdinalIgnoreCase);

        if (isCurrentSource)
        {
            _resolvedAttentionSourcePath = currentPath;
            _attentionSummary = TextAttentionService.CompareLines(
                _attentionConfig.AttentionLines,
                currentPath,
                isCurrentFileSource: true,
                getSourceLine: null,
                getTargetLine: GetTargetLineText);
            return;
        }

        // Resolve source: prefer open tab matching configured source; then disk file for configured source;
        // fallback to another open tab with the same file name if no source is explicitly configured.
        ILineIndexedFileSource? openSameNameSource = _resolveAttentionSource?.Invoke(fileNameKey, currentPath);
        string? effectiveSourcePath = configuredSource;
        ILineIndexedFileSource? sourceToRead = null;
        bool ownsSource = false;

        if (configuredSource is not null)
        {
            if (openSameNameSource is not null &&
                string.Equals(Path.GetFullPath(openSameNameSource.FilePath), configuredSource, StringComparison.OrdinalIgnoreCase))
            {
                sourceToRead = openSameNameSource;
            }
            else if (File.Exists(configuredSource))
            {
                try
                {
                    sourceToRead = PagedTextFileSource.OpenAsync(configuredSource).GetAwaiter().GetResult();
                    ownsSource = true;
                }
                catch
                {
                    sourceToRead = null;
                }
            }
        }
        else if (openSameNameSource is not null)
        {
            sourceToRead = openSameNameSource;
            effectiveSourcePath = Path.GetFullPath(openSameNameSource.FilePath);
        }

        try
        {
            if (sourceToRead is not null)
            {
                _resolvedAttentionSourcePath = effectiveSourcePath;
                foreach (int lineNum in _attentionLines)
                {
                    if (lineNum >= 1 && lineNum <= sourceToRead.LineCount)
                    {
                        _attentionSourceLines[lineNum] = sourceToRead.GetLine(lineNum).Text;
                    }
                }
            }
        }
        finally
        {
            if (ownsSource)
            {
                sourceToRead?.Dispose();
            }
        }

        _attentionSummary = TextAttentionService.CompareLines(
            _attentionConfig.AttentionLines,
            _resolvedAttentionSourcePath,
            isCurrentFileSource: false,
            getSourceLine: _resolvedAttentionSourcePath is not null
                ? n => _attentionSourceLines.TryGetValue(n, out string? txt) ? txt : null
                : null,
            getTargetLine: GetTargetLineText);
    }

    private string? GetTargetLineText(int oneBasedLine)
    {
        if (_source is null || oneBasedLine < 1 || oneBasedLine > _source.LineCount)
        {
            return null;
        }
        return _source.GetLine(oneBasedLine).Text;
    }

    private void UpdateAttentionBadge()
    {
        bool hasLines = _attentionLines.Count > 0;
        badge_text_attention_status.Visibility = hasLines ? Visibility.Visible : Visibility.Collapsed;
        bool canApply = hasLines && _attentionSummary is { IsCurrentFileSource: false, SourceFilePath: not null };
        btn_text_attention_paste.Visibility = canApply ? Visibility.Visible : Visibility.Collapsed;
        btn_text_attention_insert.Visibility = canApply ? Visibility.Visible : Visibility.Collapsed;

        if (!hasLines) return;

        if (_attentionSummary is null)
        {
            lbl_text_attention_status.Text = $"Attn: {_attentionLines.Count}";
            badge_text_attention_status.ToolTip = "Attention Lines configured";
            return;
        }

        if (_attentionSummary.IsCurrentFileSource)
        {
            lbl_text_attention_status.Text = $"Attn: {_attentionSummary.TotalAttentionLines} (Source)";
            badge_text_attention_status.ToolTip = $"Attention Lines: {TextAttentionService.FormatLineNumbersSpec(_attentionConfig.AttentionLines)}\nThis file is the source.";
            return;
        }

        if (string.IsNullOrWhiteSpace(_attentionSummary.SourceFilePath))
        {
            lbl_text_attention_status.Text = $"Attn: {_attentionSummary.TotalAttentionLines} (No source)";
            badge_text_attention_status.ToolTip = "No source file set or open with the same name. Right-click or click 'Attention Lines' to set one.";
            return;
        }

        string sourceLabel = Path.GetFileName(Path.GetDirectoryName(_attentionSummary.SourceFilePath) ?? string.Empty);
        if (string.IsNullOrEmpty(sourceLabel)) sourceLabel = _attentionSummary.SourceFilePath;

        if (_attentionSummary.DifferentCount == 0 && _attentionSummary.MissingInTargetCount == 0 && _attentionSummary.MissingInSourceCount == 0)
        {
            lbl_text_attention_status.Text = $"Attn: {_attentionSummary.MatchedCount}/{_attentionSummary.TotalAttentionLines} match";
        }
        else
        {
            var parts = new List<string>();
            if (_attentionSummary.MatchedCount > 0) parts.Add($"{_attentionSummary.MatchedCount} match");
            if (_attentionSummary.DifferentCount > 0) parts.Add($"{_attentionSummary.DifferentCount} diff");
            if (_attentionSummary.MissingInTargetCount > 0) parts.Add($"{_attentionSummary.MissingInTargetCount} missing");
            lbl_text_attention_status.Text = $"Attn: {string.Join(", ", parts)}";
        }

        badge_text_attention_status.ToolTip =
            $"Attention Lines: {TextAttentionService.FormatLineNumbersSpec(_attentionConfig.AttentionLines)}\n" +
            $"Source: {_attentionSummary.SourceFilePath}\n" +
            "Shift+V: Paste (overwrite) by line index\n" +
            "Shift+I: Insert by line index";
    }

    private void SaveAttentionConfig(TextAttentionConfig updated)
    {
        if (_source is null || _appDataStore is null) return;
        string fileNameKey = TextAttentionService.GetFileNameKey(_source.FilePath);
        _appDataStore.SaveTextAttentionConfig(fileNameKey, updated);
        ReloadAttentionConfig();
        AttentionConfigChanged?.Invoke(this, fileNameKey);
    }

    private void OnConfigureAttentionLinesClick(object sender, RoutedEventArgs e)
    {
        if (_source is null || _appDataStore is null) return;
        var dialog = new AttentionLinesDialog(_source.FilePath, _attentionConfig)
        {
            Owner = Window.GetWindow(this)
        };
        if (dialog.ShowDialog() == true)
        {
            SaveAttentionConfig(dialog.ResultConfig);
            StatusChanged?.Invoke(
                this,
                dialog.ResultConfig.AttentionLines.Count == 0
                    ? "Cleared Attention Lines"
                    : $"Attention Lines updated ({dialog.ResultConfig.AttentionLines.Count} line(s): {TextAttentionService.FormatLineNumbersSpec(dialog.ResultConfig.AttentionLines)})");
        }
    }

    private void OnToggleAttentionLinesClick(object sender, RoutedEventArgs e)
    {
        if (_source is null || _appDataStore is null) return;
        var selected = lst_text_virtual.SelectedItems.OfType<TextLine>().Select(l => l.LineNumber).Distinct().ToList();
        if (selected.Count == 0)
        {
            StatusChanged?.Invoke(this, "Select one or more lines to toggle Attention Lines");
            return;
        }

        var nextLines = new SortedSet<int>(_attentionConfig.AttentionLines);
        bool allPresent = selected.All(n => nextLines.Contains(n));
        foreach (int n in selected)
        {
            if (allPresent) nextLines.Remove(n);
            else nextLines.Add(n);
        }

        // If adding attention lines and no source file is configured yet, keep source null
        // (user can explicitly set source or compare with another open same-name tab).
        SaveAttentionConfig(new TextAttentionConfig
        {
            AttentionLines = [.. nextLines],
            SourceFilePath = _attentionConfig.SourceFilePath
        });

        StatusChanged?.Invoke(this, allPresent
            ? $"Removed {selected.Count} line(s) from Attention Lines"
            : $"Added {selected.Count} line(s) to Attention Lines");
    }

    private void OnSetAsAttentionSourceClick(object sender, RoutedEventArgs e)
    {
        if (_source is null || _appDataStore is null) return;
        string fullPath = Path.GetFullPath(_source.FilePath);
        SaveAttentionConfig(new TextAttentionConfig
        {
            AttentionLines = [.. _attentionConfig.AttentionLines],
            SourceFilePath = fullPath
        });
        StatusChanged?.Invoke(this, $"Set Attention Source to: {fullPath}");
    }

    private void OnClearAttentionLinesClick(object sender, RoutedEventArgs e)
    {
        if (_source is null || _appDataStore is null) return;
        SaveAttentionConfig(new TextAttentionConfig
        {
            AttentionLines = [],
            SourceFilePath = _attentionConfig.SourceFilePath
        });
        StatusChanged?.Invoke(this, "Cleared Attention Lines for this file name");
    }

    private void OnPasteAttentionLinesClick(object sender, RoutedEventArgs e) =>
        _ = ApplyAttentionLinesAsync(AttentionLineApplyMode.Paste);

    private void OnInsertAttentionLinesClick(object sender, RoutedEventArgs e) =>
        _ = ApplyAttentionLinesAsync(AttentionLineApplyMode.Insert);

    public async Task ApplyAttentionLinesAsync(AttentionLineApplyMode mode)
    {
        if (_source is null) return;

        if (_attentionLines.Count == 0)
        {
            StatusChanged?.Invoke(this, "No Attention Lines configured for this file name");
            return;
        }

        // Ensure latest source snapshot before applying
        RebuildAttentionComparisonSnapshot();

        if (_attentionSummary?.IsCurrentFileSource == true)
        {
            StatusChanged?.Invoke(this, "Current file is the Attention Source — open a target file with the same name to paste/insert");
            return;
        }

        if (string.IsNullOrWhiteSpace(_resolvedAttentionSourcePath) || _attentionSourceLines.Count == 0)
        {
            StatusChanged?.Invoke(this, "No Attention Source lines available — set a source file or open a source tab with the same name");
            return;
        }

        string actionLabel = mode == AttentionLineApplyMode.Paste ? "Pasted" : "Inserted";

        if (_isEditMode)
        {
            var result = TextAttentionService.ApplyAttentionLines(
                txt_text_editor.Text,
                _attentionConfig.AttentionLines,
                n => _attentionSourceLines.TryGetValue(n, out string? txt) ? txt : null,
                mode);

            if (result.AppliedCount == 0)
            {
                StatusChanged?.Invoke(this, "No matching source lines found to apply");
                return;
            }

            txt_text_editor.Text = result.UpdatedText;
            string padSuffix = result.PaddedBlankLines > 0 ? $" (padded {result.PaddedBlankLines} blank line(s))" : string.Empty;
            StatusChanged?.Invoke(this, $"{actionLabel} {result.AppliedCount} attention line(s) into editor (unsaved){padSuffix}");
            return;
        }

        try
        {
            string targetPath = _source.FilePath;
            var doc = await _textDocumentService.LoadForEditAsync(targetPath);
            var result = TextAttentionService.ApplyAttentionLines(
                doc.Text,
                _attentionConfig.AttentionLines,
                n => _attentionSourceLines.TryGetValue(n, out string? txt) ? txt : null,
                mode);

            if (result.AppliedCount == 0)
            {
                StatusChanged?.Invoke(this, "No matching source lines found to apply");
                return;
            }

            var updatedDoc = doc with { Text = result.UpdatedText };
            await _textDocumentService.SaveAsync(updatedDoc, targetPath);

            // Notify MainWindow so it reloads the paged source and refreshes same-name tabs
            FileSaved?.Invoke(this, targetPath);
            ReloadAttentionConfig();

            string padSuffix = result.PaddedBlankLines > 0 ? $" (padded {result.PaddedBlankLines} blank line(s))" : string.Empty;
            StatusChanged?.Invoke(this, $"{actionLabel} {result.AppliedCount} attention line(s) from '{Path.GetFileName(Path.GetDirectoryName(_resolvedAttentionSourcePath) ?? string.Empty)}/{Path.GetFileName(_resolvedAttentionSourcePath)}'{padSuffix}");
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke(this, $"Failed to apply Attention Lines: {ex.Message}");
            MessageBox.Show(
                Window.GetWindow(this),
                ex.Message,
                "Attention Lines Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    public void JumpToLine(int oneBasedLine) => JumpToSqlLine(oneBasedLine);

    private void ScheduleMaxLineLengthScan(ILineIndexedFileSource source)
    {
        int version = ++_maxLineScanVersion;
        if (source.LineCount <= 0)
        {
            UpdateMaxLineInfo(new MaxLineLengthInfo(0, 0));
            return;
        }

        _ = Task.Run(() =>
        {
            try
            {
                var info = TextLineStatsService.ComputeMaxLineLength(source);
                Dispatcher.BeginInvoke(() =>
                {
                    if (version == _maxLineScanVersion && ReferenceEquals(_source, source))
                    {
                        UpdateMaxLineInfo(info);
                    }
                });
            }
            catch
            {
                // Source may be disposed while switching/closing tabs.
            }
        });
    }

    private void UpdateMaxLineInfo(MaxLineLengthInfo? info)
    {
        MaxLineInfo = info;
        MaxLineInfoChanged?.Invoke(this, info);
    }

    // --- Collapsible Sections (YAML, JSON, Code, XML/HTML) ---

    private void RebuildFoldRegions(SyntaxLanguage language)
    {
        _collapsedFoldStarts.Clear();
        _foldRegionsByStart.Clear();
        _foldRegions = _source is not null
            ? CodeFoldingService.DetectRegions(_source, language.Id)
            : [];

        foreach (var region in _foldRegions)
        {
            _foldRegionsByStart[region.StartLine] = region;
        }

        bool hasFolds = _foldRegions.Count > 0;
        btn_fold_collapse_all.Visibility = hasFolds ? Visibility.Visible : Visibility.Collapsed;
        btn_fold_expand_all.Visibility = hasFolds ? Visibility.Visible : Visibility.Collapsed;

        if (_source is not null)
        {
            RebuildVisibleLineList(_source);
        }
        RefreshVisibleFoldIndicators();
    }

    private void RebuildVisibleLineList(ILineIndexedFileSource source)
    {
        int[]? visible = CodeFoldingService.ComputeVisibleLineNumbers(
            source.LineCount,
            _foldRegions,
            _collapsedFoldStarts,
            _searchFilteredLineNumbers);

        _currentLineList = new VirtualizingTextLineList(source, visible);
        _isListFiltered = visible is not null;
        lst_text_virtual.ItemsSource = _currentLineList;
    }

    private void RefreshVisibleFoldIndicators()
    {
        for (int i = 0; i < lst_text_virtual.Items.Count; i++)
        {
            if (lst_text_virtual.ItemContainerGenerator.ContainerFromIndex(i) is ListBoxItem item)
            {
                ApplyFoldStateToItem(item);
            }
        }
    }

    private void ApplyFoldStateToItem(ListBoxItem item)
    {
        var btn = FindVisualChildByName<Button>(item, "btn_fold_toggle");
        var badge = FindVisualChildByName<Border>(item, "badge_folded_lines");
        var lbl = FindVisualChildByName<TextBlock>(item, "lbl_folded_lines");

        if (item.DataContext is not TextLine line || !_foldRegionsByStart.TryGetValue(line.LineNumber, out var region))
        {
            if (btn is not null) btn.Visibility = Visibility.Hidden;
            if (badge is not null) badge.Visibility = Visibility.Collapsed;
            return;
        }

        bool isCollapsed = _collapsedFoldStarts.Contains(line.LineNumber);
        if (btn is not null)
        {
            btn.Visibility = Visibility.Visible;
            btn.Content = isCollapsed ? "▸" : "▾";
            btn.ToolTip = isCollapsed
                ? $"Expand section (lines {region.StartLine:N0}–{region.EndLine:N0})"
                : $"Collapse section (lines {region.StartLine:N0}–{region.EndLine:N0})";
        }

        if (badge is not null)
        {
            badge.Visibility = isCollapsed ? Visibility.Visible : Visibility.Collapsed;
            if (isCollapsed && lbl is not null)
            {
                lbl.Text = $"⋯ {region.HiddenLineCount:N0} line{(region.HiddenLineCount == 1 ? "" : "s")}";
            }
        }
    }

    private static T? FindVisualChildByName<T>(DependencyObject parent, string name) where T : FrameworkElement
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T fe && fe.Name == name)
            {
                return fe;
            }
            var found = FindVisualChildByName<T>(child, name);
            if (found is not null) return found;
        }
        return null;
    }

    private void ToggleFoldAtLine(int startLine)
    {
        if (_source is null || !_foldRegionsByStart.ContainsKey(startLine)) return;

        bool collapsed;
        if (_collapsedFoldStarts.Remove(startLine))
        {
            collapsed = false;
        }
        else
        {
            _collapsedFoldStarts.Add(startLine);
            collapsed = true;
        }

        RebuildVisibleLineList(_source);
        RefreshVisibleFoldIndicators();
        var region = _foldRegionsByStart[startLine];
        StatusChanged?.Invoke(this, collapsed
            ? $"Collapsed lines {region.StartLine:N0}–{region.EndLine:N0} ({region.HiddenLineCount:N0} hidden)"
            : $"Expanded lines {region.StartLine:N0}–{region.EndLine:N0}");
    }

    private void EnsureLineUnfolded(int oneBasedLine)
    {
        if (_source is null || _collapsedFoldStarts.Count == 0) return;

        var toExpand = _foldRegions
            .Where(r => _collapsedFoldStarts.Contains(r.StartLine) && oneBasedLine > r.StartLine && oneBasedLine <= r.EndLine)
            .Select(r => r.StartLine)
            .ToList();

        if (toExpand.Count == 0) return;
        foreach (int start in toExpand)
        {
            _collapsedFoldStarts.Remove(start);
        }
        RebuildVisibleLineList(_source);
        RefreshVisibleFoldIndicators();
    }

    private void OnFoldToggleClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: TextLine line })
        {
            ToggleFoldAtLine(line.LineNumber);
            e.Handled = true;
        }
    }

    private void OnFoldedBadgeClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: TextLine line })
        {
            ToggleFoldAtLine(line.LineNumber);
            e.Handled = true;
        }
    }

    private void OnToggleFoldSelectedClick(object sender, RoutedEventArgs e)
    {
        if (lst_text_virtual.SelectedItem is not TextLine line) return;
        if (_foldRegionsByStart.ContainsKey(line.LineNumber))
        {
            ToggleFoldAtLine(line.LineNumber);
            return;
        }

        // Find innermost enclosing foldable section
        var enclosing = _foldRegions
            .Where(r => line.LineNumber > r.StartLine && line.LineNumber <= r.EndLine)
            .OrderByDescending(r => r.StartLine)
            .FirstOrDefault();

        if (enclosing is not null)
        {
            ToggleFoldAtLine(enclosing.StartLine);
        }
    }

    private void OnCollapseAllFoldsClick(object sender, RoutedEventArgs e)
    {
        if (_source is null || _foldRegions.Count == 0) return;
        _collapsedFoldStarts.Clear();
        foreach (var region in _foldRegions)
        {
            _collapsedFoldStarts.Add(region.StartLine);
        }
        RebuildVisibleLineList(_source);
        RefreshVisibleFoldIndicators();
        StatusChanged?.Invoke(this, $"Collapsed {_foldRegions.Count:N0} section(s)");
    }

    private void OnExpandAllFoldsClick(object sender, RoutedEventArgs e)
    {
        if (_source is null || _collapsedFoldStarts.Count == 0) return;
        int count = _collapsedFoldStarts.Count;
        _collapsedFoldStarts.Clear();
        RebuildVisibleLineList(_source);
        RefreshVisibleFoldIndicators();
        StatusChanged?.Invoke(this, $"Expanded {count:N0} section(s)");
    }
}
