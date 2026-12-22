using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;
using TinyFileViewer.Presentation.Virtualization;

namespace TinyFileViewer.Presentation.Controls;

public partial class TextFileViewerControl : UserControl
{
    private ILineIndexedFileSource? _source;
    private IClipboardService? _clipboard;
    private int _lastSearchLine = 1;

    public event EventHandler<string>? StatusChanged;

    public TextFileViewerControl()
    {
        InitializeComponent();
    }

    public void LoadSource(ILineIndexedFileSource source, IClipboardService clipboard)
    {
        _source = source;
        _clipboard = clipboard;
        _lastSearchLine = 1;

        lst_text_virtual.ItemsSource = new VirtualizingTextLineList(source);
        txt_range_start.Text = "1";
        txt_range_end.Text = Math.Min(100, Math.Max(1, source.LineCount)).ToString();
        StatusChanged?.Invoke(this, $"Loaded {source.LineCount:N0} lines ({source.EncodingName})");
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
    }

    private void OnListSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_source is null) return;
        var stats = _source.GetCacheStats();
        StatusChanged?.Invoke(this, $"Selected {lst_text_virtual.SelectedItems.Count:N0} line(s) | Cache: {stats.CachedPages}/{stats.Capacity} pages ({stats.HitRate:P0} hit)");
    }
}
