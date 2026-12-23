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
    private StringComparison _activeSearchComparison = StringComparison.OrdinalIgnoreCase;

    private readonly HashSet<int> _highlightedLines = [];
    private Action<IReadOnlyCollection<int>>? _onHighlightsChanged;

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
    private readonly ISqlQueryAnalyzer _sqlQueryAnalyzer = new SqlQueryAnalyzer();
    private SqlQueryInsights _sqlInsights = SqlQueryInsights.Empty;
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

    public bool ClickToCopyEnabled { get; set; }
    public bool IsEditMode => _isEditMode;
    public bool HasUnsavedChanges => _hasUnsavedChanges;
    public string CurrentEditorText => txt_text_editor.Text;

    public event EventHandler<string>? StatusChanged;
    public event EventHandler<bool>? DirtyStateChanged;
    public event EventHandler<bool>? EditModeChanged;
    public event EventHandler<string>? FileSaved;
    public event EventHandler<string>? EditorTextChanged;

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
        ITextDocumentService? textDocumentService = null)
    {
        _source = source;
        _clipboard = clipboard;
        ResetSearchState();
        _onHighlightsChanged = onHighlightsChanged;
        _syntaxHighlighter = syntaxHighlighter;
        _autoDetectSyntax = autoDetectSyntax;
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

        lst_text_virtual.ItemsSource = new VirtualizingTextLineList(source);
        txt_range_start.Text = "1";
        txt_range_end.Text = Math.Min(100, Math.Max(1, source.LineCount)).ToString();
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
        lst_text_virtual.ItemsSource = new VirtualizingTextLineList(newSource);
        txt_range_start.Text = "1";
        txt_range_end.Text = Math.Min(100, Math.Max(1, newSource.LineCount)).ToString();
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
        if (IsSqlLanguageActive())
        {
            RefreshSqlInsights(txt_text_editor.Text);
        }
        EditorTextChanged?.Invoke(this, txt_text_editor.Text);
    }

    private void OnEditorSelectionChanged(object sender, RoutedEventArgs e)
    {
        UpdateEditorCaretStatus();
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

    private void OnEditWrapChanged(object sender, RoutedEventArgs e)
    {
        bool wrap = btn_edit_wrap.IsChecked == true;
        txt_text_editor.TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap;
        border_edit_gutter.Visibility = wrap ? Visibility.Collapsed : Visibility.Visible;
        StatusChanged?.Invoke(this, wrap ? "Word Wrap: ON" : "Word Wrap: OFF");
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
        }
    }

    private void ApplyHighlightToItem(ListBoxItem item)
    {
        if (item.DataContext is not TextLine line) return;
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

        lst_text_virtual.SelectedIndex = line - 1;
        lst_text_virtual.ScrollIntoView(lst_text_virtual.Items[line - 1]);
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
    public void NavigateSearch(bool forward = true)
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
        if (!string.Equals(query, _activeSearchQuery, StringComparison.Ordinal) ||
            comparison != _activeSearchComparison)
        {
            ExecuteSearch(jumpToFirst: false);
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

    private void ExecuteSearch(bool jumpToFirst)
    {
        if (_source is null) return;

        string query = txt_text_search.Text;
        StringComparison comparison = GetSearchComparison();

        if (string.IsNullOrEmpty(query))
        {
            ClearSearchState();
            return;
        }

        using var activity = ViewerTelemetry.Source.StartActivity("TextSearch");
        activity?.SetTag("query.length", query.Length);
        activity?.SetTag("match_case", comparison == StringComparison.Ordinal);

        _activeSearchQuery = query;
        _activeSearchComparison = comparison;
        _searchMatches = TextSearchService.FindAllMatches(_source, query, comparison);
        _currentMatchIndex = jumpToFirst && _searchMatches.Count > 0 ? 0 : -1;

        activity?.SetTag("match.count", _searchMatches.Count);

        UpdateSearchVisuals();

        if (_searchMatches.Count == 0)
        {
            StatusChanged?.Invoke(this, $"'{query}' not found");
            return;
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
    }

    private void NavigateToCurrentMatch()
    {
        if (_currentMatchIndex < 0 || _currentMatchIndex >= _searchMatches.Count) return;

        var match = _searchMatches[_currentMatchIndex];
        UpdateSearchVisuals();

        int itemIndex = match.LineNumber - 1;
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

        string capNote = _searchMatches.Count >= TextSearchService.DefaultMaxMatches ? "+" : string.Empty;
        lbl_text_search_count.Text = _searchMatches.Count == 0
            ? "0/0"
            : _currentMatchIndex >= 0
                ? $"{_currentMatchIndex + 1}/{_searchMatches.Count}{capNote}"
                : $"{_searchMatches.Count}{capNote}";

        int activeLine = 0;
        int activeStart = -1;
        if (_currentMatchIndex >= 0 && _currentMatchIndex < _searchMatches.Count)
        {
            activeLine = _searchMatches[_currentMatchIndex].LineNumber;
            activeStart = _searchMatches[_currentMatchIndex].Start;
        }

        int nextRev = (SearchContext?.Revision ?? 0) + 1;
        SearchContext = new SearchHighlightContext
        {
            Query = _activeSearchQuery,
            Comparison = _activeSearchComparison,
            ActiveLineNumber = activeLine,
            ActiveMatchStart = activeStart,
            Revision = nextRev
        };

        RefreshVisibleSyntaxTokens();
    }

    private void ClearSearchState()
    {
        _searchMatches = [];
        _currentMatchIndex = -1;
        _activeSearchQuery = string.Empty;
        UpdateSearchVisuals();
    }

    private void ResetSearchState()
    {
        txt_text_search.Text = string.Empty;
        ClearSearchState();
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_source is null) return;
        ExecuteSearch(jumpToFirst: false);
    }

    private void OnSearchMatchCaseChanged(object sender, RoutedEventArgs e)
    {
        if (_source is null || string.IsNullOrEmpty(txt_text_search.Text)) return;
        ExecuteSearch(jumpToFirst: false);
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
    }

    private void OnListSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_source is null) return;
        var stats = _source.GetCacheStats();
        StatusChanged?.Invoke(this, $"Selected {lst_text_virtual.SelectedItems.Count:N0} line(s) | Cache: {stats.CachedPages}/{stats.Capacity} pages ({stats.HitRate:P0} hit)");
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
            RefreshSqlInsights();
        }
        else
        {
            btn_sql_panel_toggle.Visibility = Visibility.Collapsed;
            SetSqlPanelVisible(false);
            _sqlInsights = SqlQueryInsights.Empty;
        }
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
        StatusChanged?.Invoke(this, _isSqlPanelExpanded ? "SQL Fields panel expanded" : "SQL Fields panel collapsed");
    }

    private void OnSqlPanelCollapseClick(object sender, RoutedEventArgs e)
    {
        btn_sql_panel_toggle.IsChecked = false;
    }

    private void RefreshSqlInsights(string? overrideText = null)
    {
        if (!IsSqlLanguageActive())
        {
            _sqlInsights = SqlQueryInsights.Empty;
            ApplySqlFilter();
            return;
        }

        string sqlText;
        if (overrideText is not null)
        {
            sqlText = overrideText;
        }
        else if (_isEditMode)
        {
            sqlText = txt_text_editor.Text;
        }
        else if (_source is not null && _source.LineCount > 0)
        {
            int maxLines = Math.Min(_source.LineCount, 20000);
            IReadOnlyList<TextLine> lines = _source.GetLines(0, maxLines);
            sqlText = string.Join(Environment.NewLine, lines.Select(l => l.Text));
        }
        else
        {
            sqlText = string.Empty;
        }

        _sqlInsights = _sqlQueryAnalyzer.Analyze(sqlText);
        ApplySqlFilter();
    }

    private void ApplySqlFilter()
    {
        string filter = txt_sql_filter.Text.Trim();
        bool hasFilter = !string.IsNullOrEmpty(filter);

        List<SqlFieldValuePair> selectList = hasFilter
            ? _sqlInsights.SelectPairs.Where(p => MatchesSqlFilter(p, filter)).ToList()
            : [.. _sqlInsights.SelectPairs];

        List<SqlFieldValuePair> whereList = hasFilter
            ? _sqlInsights.WherePairs.Where(p => MatchesSqlFilter(p, filter)).ToList()
            : [.. _sqlInsights.WherePairs];

        ic_sql_select_pairs.ItemsSource = selectList;
        ic_sql_where_pairs.ItemsSource = whereList;

        lbl_sql_select_header.Text = $"SELECT ({selectList.Count})";
        lbl_sql_select_header.Visibility = selectList.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        lbl_sql_where_header.Text = $"WHERE ({whereList.Count})";
        lbl_sql_where_header.Visibility = whereList.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        int total = selectList.Count + whereList.Count;
        lbl_sql_count.Text = total.ToString();
        lbl_sql_empty.Visibility = total == 0 ? Visibility.Visible : Visibility.Collapsed;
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
        lst_text_virtual.SelectedIndex = clamped - 1;
        lst_text_virtual.ScrollIntoView(lst_text_virtual.Items[clamped - 1]);
        StatusChanged?.Invoke(this, $"Jumped to line {clamped:N0}");
    }
}
