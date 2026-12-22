using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;
using TinyFileViewer.Presentation.Virtualization;

namespace TinyFileViewer.Presentation.Controls;

public partial class TextFileViewerControl : UserControl, IDocumentViewerControl
{
    private ILineIndexedFileSource? _source;
    private IClipboardService? _clipboard;
    private int _lastSearchLine = 1;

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

    public bool ClickToCopyEnabled { get; set; }
    public event EventHandler<string>? StatusChanged;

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
        bool autoDetectSyntax = false)
    {
        _source = source;
        _clipboard = clipboard;
        _lastSearchLine = 1;
        _onHighlightsChanged = onHighlightsChanged;
        _syntaxHighlighter = syntaxHighlighter;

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
        if (!ClickToCopyEnabled || _clipboard is null) return;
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

    private void OnFindNextClick(object sender, RoutedEventArgs e)
    {
        if (_source is null || string.IsNullOrEmpty(txt_text_search.Text)) return;

        string query = txt_text_search.Text;
        int total = _source.LineCount;
        for (int offset = 0; offset < total; offset++)
        {
            int lineNum = ((_lastSearchLine - 1 + offset) % total) + 1;
            var line = _source.GetLine(lineNum);
            if (line.Text.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                _lastSearchLine = lineNum + 1;
                lst_text_virtual.SelectedIndex = lineNum - 1;
                lst_text_virtual.ScrollIntoView(lst_text_virtual.Items[lineNum - 1]);
                StatusChanged?.Invoke(this, $"Found '{query}' at line {lineNum:N0}");
                return;
            }
        }

        StatusChanged?.Invoke(this, $"'{query}' not found");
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

    private static T? FindVisualParent<T>(DependencyObject child) where T : DependencyObject
    {
        DependencyObject? current = child;
        while (current is not null)
        {
            if (current is T match) return match;
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match) return match;
            var nested = FindVisualChild<T>(child);
            if (nested is not null) return nested;
        }
        return null;
    }
}
