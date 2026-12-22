using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Infrastructure.Files;
using TinyFileViewer.Presentation.Virtualization;

namespace TinyFileViewer.Presentation.Controls;

public partial class CsvViewerControl : UserControl
{
    private VirtualizedCsvSource? _csvSource;
    private ICsvParser? _parser;
    private IClipboardService? _clipboard;

    public event EventHandler<string>? StatusChanged;

    public CsvViewerControl()
    {
        InitializeComponent();
    }

    public void LoadSource(VirtualizedCsvSource csvSource, ICsvParser parser, IClipboardService clipboard)
    {
        _csvSource = csvSource;
        _parser = parser;
        _clipboard = clipboard;

        dg_csv_virtual.Columns.Clear();
        for (int i = 0; i < csvSource.Headers.Count; i++)
        {
            string headerText = string.IsNullOrWhiteSpace(csvSource.Headers[i])
                ? $"Col {i + 1}"
                : csvSource.Headers[i];

            var col = new DataGridTextColumn
            {
                Header = headerText.Replace("_", "__"),
                Binding = new Binding($"[{i}]") { Mode = BindingMode.OneWay },
                Width = new DataGridLength(1, DataGridLengthUnitType.Auto),
                MaxWidth = 360
            };
            dg_csv_virtual.Columns.Add(col);
        }

        dg_csv_virtual.ItemsSource = new VirtualizingCsvRowList(csvSource);
        string delimLabel = csvSource.Delimiter == '\t' ? "TAB" : $"'{csvSource.Delimiter}'";
        lbl_csv_info.Text = $"{csvSource.DataRowCount:N0} rows × {csvSource.ColumnCount} cols | Delim: {delimLabel}";
        StatusChanged?.Invoke(this, $"Loaded CSV: {csvSource.DataRowCount:N0} rows, {csvSource.ColumnCount} columns");
    }

    private async void OnCopyFullClick(object sender, RoutedEventArgs e)
    {
        if (_csvSource is null || _clipboard is null) return;
        string full = await _csvSource.GetFullCsvTextAsync();
        _clipboard.SetText(full);
        StatusChanged?.Invoke(this, $"Copied full CSV ({_csvSource.DataRowCount:N0} data rows)");
    }

    private void OnCopySelectedClick(object sender, RoutedEventArgs e) => CopySelectedCellsOrRows();

    private void CopySelectedCellsOrRows()
    {
        if (_csvSource is null || _parser is null || _clipboard is null) return;

        if (dg_csv_virtual.SelectedCells.Count == 0)
        {
            StatusChanged?.Invoke(this, "No cells or rows selected");
            return;
        }

        bool includeHeaders = chk_csv_include_headers.IsChecked == true;
        var cellsByRow = dg_csv_virtual.SelectedCells
            .Where(c => c.Item is CsvRowProxy && c.Column is not null)
            .GroupBy(c => ((CsvRowProxy)c.Item).RowIndex)
            .OrderBy(g => g.Key)
            .ToList();

        if (cellsByRow.Count == 0) return;

        var selectedColIndices = cellsByRow
            .SelectMany(g => g.Select(c => c.Column.DisplayIndex))
            .Distinct()
            .OrderBy(i => i)
            .ToList();

        var outputRows = new List<IReadOnlyList<string>>();
        if (includeHeaders)
        {
            var headerRow = selectedColIndices
                .Select(colIdx => colIdx < _csvSource.Headers.Count ? _csvSource.Headers[colIdx] : string.Empty)
                .ToList();
            outputRows.Add(headerRow);
        }

        foreach (var rowGroup in cellsByRow)
        {
            var fullRow = _csvSource.GetRow(rowGroup.Key);
            var presentCols = rowGroup.Select(c => c.Column.DisplayIndex).ToHashSet();
            var sliced = selectedColIndices
                .Select(colIdx => presentCols.Contains(colIdx) && colIdx < fullRow.Count ? fullRow[colIdx] : string.Empty)
                .ToList();
            outputRows.Add(sliced);
        }

        string formatted = _parser.FormatRows(outputRows, _csvSource.Delimiter);
        _clipboard.SetText(formatted);
        StatusChanged?.Invoke(this, $"Copied {cellsByRow.Count:N0} row(s) × {selectedColIndices.Count} col(s) as CSV");
    }

    private void OnGridPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.C && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            CopySelectedCellsOrRows();
            e.Handled = true;
        }
    }

    private void OnSelectedCellsChanged(object sender, SelectedCellsChangedEventArgs e)
    {
        if (_csvSource is null) return;
        var stats = _csvSource.GetCacheStats();
        StatusChanged?.Invoke(this, $"Selected {dg_csv_virtual.SelectedCells.Count:N0} cell(s) | Row Cache: {stats.CachedPages}/{stats.Capacity} ({stats.HitRate:P0} hit)");
    }
}
