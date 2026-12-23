using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Files;
using TinyFileViewer.Presentation.Virtualization;

namespace TinyFileViewer.Presentation.Controls;

public partial class CsvViewerControl : UserControl, IEditableDocumentControl
{
    private VirtualizedCsvSource? _csvSource;
    private ILineIndexedFileSource? _textSource;
    private ICsvParser? _parser;
    private IClipboardService? _clipboard;
    private IAppDataStore? _appData;
    private ITextDocumentService? _textDocumentService;
    private bool _isEditMode;

    private readonly Dictionary<int, string> _highlightedRows = [];
    private readonly Dictionary<CsvCellCoord, string> _highlightedCells = [];

    private double _zoom = 1.0;
    private bool _isPanning;
    private Point _panStart;
    private double _panStartH;
    private double _panStartV;
    private ScrollViewer? _gridScrollViewer;

    public bool ClickToCopyEnabled { get; set; }
    public bool IsEditMode => _isEditMode;
    public bool HasUnsavedChanges => ctrl_csv_editor.HasUnsavedChanges;

    public event EventHandler<string>? StatusChanged;
    public event EventHandler<bool>? DirtyStateChanged;
    public event EventHandler<bool>? EditModeChanged;
    public event EventHandler<string>? FileSaved;

    public CsvViewerControl()
    {
        InitializeComponent();
        HighlightBrushHelper.PopulateColorSelector(cmb_csv_highlight_color);
        ctrl_csv_editor.StatusChanged += (_, msg) => StatusChanged?.Invoke(this, msg);
        ctrl_csv_editor.DirtyStateChanged += (_, dirty) => DirtyStateChanged?.Invoke(this, dirty);
        ctrl_csv_editor.FileSaved += (_, path) => FileSaved?.Invoke(this, path);
    }

    public void RefreshTheme()
    {
        RefreshVisibleHighlights();
        ctrl_csv_editor.RefreshTheme();
    }

    public void LoadSource(
        VirtualizedCsvSource csvSource,
        ICsvParser parser,
        IClipboardService clipboard,
        IAppDataStore? appData = null,
        ILineIndexedFileSource? underlyingTextSource = null,
        ITextDocumentService? textDocumentService = null)
    {
        _csvSource = csvSource;
        _textSource = underlyingTextSource;
        _parser = parser;
        _clipboard = clipboard;
        _appData = appData;
        _textDocumentService = textDocumentService;

        if (_textSource is not null)
        {
            ctrl_csv_editor.LoadSource(_textSource, clipboard, textDocumentService: _textDocumentService);
        }

        _highlightedRows.Clear();
        _highlightedCells.Clear();
        if (_appData is not null)
        {
            var saved = _appData.GetCsvHighlights(csvSource.FilePath);
            foreach (int r in saved.HighlightedRows)
            {
                _highlightedRows[r] = saved.HighlightedRowColors.TryGetValue(r, out string? hex) ? hex : string.Empty;
            }
            foreach (var kvp in saved.HighlightedRowColors)
            {
                _highlightedRows[kvp.Key] = kvp.Value;
            }
            foreach (var c in saved.HighlightedCells)
            {
                _highlightedCells[c] = string.Empty;
            }
            foreach (var cc in saved.HighlightedCellColors)
            {
                _highlightedCells[new CsvCellCoord(cc.RowIndex, cc.ColumnIndex)] = cc.ColorHex;
            }
        }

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

    public void RefreshViewSource(VirtualizedCsvSource newCsvSource, ILineIndexedFileSource newTextSource)
    {
        if (_parser is null || _clipboard is null) return;
        _textSource = newTextSource;
        ctrl_csv_editor.RefreshViewSource(newTextSource);
        LoadSource(newCsvSource, _parser, _clipboard, _appData, newTextSource, _textDocumentService);
    }

    public async Task<bool> SetEditModeAsync(bool enabled)
    {
        if (_csvSource is null || _textSource is null) return false;
        if (_isEditMode == enabled) return true;

        bool ok = await ctrl_csv_editor.SetEditModeAsync(enabled);
        if (!ok) return false;

        _isEditMode = enabled;
        tb_csv_actions.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;
        dg_csv_virtual.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;
        ctrl_csv_editor.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;

        EditModeChanged?.Invoke(this, enabled);
        return true;
    }

    public Task<bool> SaveAsync() => ctrl_csv_editor.SaveAsync();
    public Task<bool> SaveAsAsync() => ctrl_csv_editor.SaveAsAsync();
    public Task<bool> ConfirmDiscardOrSaveAsync() => ctrl_csv_editor.ConfirmDiscardOrSaveAsync();

    private void SetZoom(double newZoom)
    {
        _zoom = Math.Clamp(newZoom, 0.5, 2.5);
        scale_csv.ScaleX = _zoom;
        scale_csv.ScaleY = _zoom;
        lbl_csv_zoom.Text = $"{_zoom * 100:F0}%";
    }

    private void OnZoomInClick(object sender, RoutedEventArgs e) => SetZoom(_zoom * 1.15);
    private void OnZoomOutClick(object sender, RoutedEventArgs e) => SetZoom(_zoom / 1.15);
    private void OnZoomResetClick(object sender, RoutedEventArgs e) => SetZoom(1.0);

    private void OnGridPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            SetZoom(e.Delta > 0 ? _zoom * 1.1 : _zoom / 1.1);
            e.Handled = true;
        }
    }

    private void OnGridPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle)
        {
            _gridScrollViewer ??= FindVisualChild<ScrollViewer>(dg_csv_virtual);
            if (_gridScrollViewer is not null)
            {
                _isPanning = true;
                _panStart = e.GetPosition(dg_csv_virtual);
                _panStartH = _gridScrollViewer.HorizontalOffset;
                _panStartV = _gridScrollViewer.VerticalOffset;
                dg_csv_virtual.Cursor = Cursors.ScrollAll;
                dg_csv_virtual.CaptureMouse();
                e.Handled = true;
            }
        }
    }

    private void OnGridPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isPanning || _gridScrollViewer is null) return;
        Point current = e.GetPosition(dg_csv_virtual);
        _gridScrollViewer.ScrollToHorizontalOffset(_panStartH - (current.X - _panStart.X));
        _gridScrollViewer.ScrollToVerticalOffset(_panStartV - (current.Y - _panStart.Y));
    }

    private void OnGridPreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle && _isPanning)
        {
            _isPanning = false;
            dg_csv_virtual.ReleaseMouseCapture();
            dg_csv_virtual.Cursor = Cursors.Arrow;
            e.Handled = true;
        }
    }

    private void OnGridPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!ClickToCopyEnabled || _csvSource is null || _parser is null || _clipboard is null) return;
        if (e.OriginalSource is not DependencyObject dep) return;

        var cell = FindVisualParent<DataGridCell>(dep);
        if (cell is not null && cell.DataContext is CsvRowProxy rowProxy && cell.Column is not null)
        {
            int colIdx = cell.Column.DisplayIndex;
            string value = rowProxy[colIdx];
            _clipboard.SetText(value);
            StatusChanged?.Invoke(this, $"Copied cell ({rowProxy.RowNumber}, {colIdx + 1}): {TruncatePreview(value)}");
            return;
        }

        var rowHeader = FindVisualParent<DataGridRowHeader>(dep);
        if (rowHeader is not null && rowHeader.DataContext is CsvRowProxy headerRowProxy)
        {
            var fullRow = _csvSource.GetRow(headerRowProxy.RowIndex);
            string formatted = _parser.FormatRows([fullRow], _csvSource.Delimiter);
            _clipboard.SetText(formatted);
            StatusChanged?.Invoke(this, $"Copied row {headerRowProxy.RowNumber:N0}");
        }
    }

    private void OnLoadingRow(object? sender, DataGridRowEventArgs e)
    {
        Dispatcher.BeginInvoke(() => ApplyHighlightToRow(e.Row), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void ApplyHighlightToRow(DataGridRow row)
    {
        if (row.Item is not CsvRowProxy proxy) return;

        if (_highlightedRows.TryGetValue(proxy.RowIndex, out string? rowHex))
        {
            Brush? rowBrush = HighlightBrushHelper.CreateHighlightBrush(rowHex, this);
            if (rowBrush is not null)
            {
                row.Background = rowBrush;
            }
        }
        else
        {
            row.ClearValue(Control.BackgroundProperty);
        }

        for (int i = 0; i < dg_csv_virtual.Columns.Count; i++)
        {
            var col = dg_csv_virtual.Columns[i];
            if (col.GetCellContent(row)?.Parent is DataGridCell cell)
            {
                if (_highlightedCells.TryGetValue(new CsvCellCoord(proxy.RowIndex, col.DisplayIndex), out string? cellHex))
                {
                    Brush? cellBrush = HighlightBrushHelper.CreateHighlightBrush(cellHex, this);
                    if (cellBrush is not null)
                    {
                        cell.Background = cellBrush;
                    }
                }
                else
                {
                    cell.ClearValue(Control.BackgroundProperty);
                }
            }
        }
    }

    private void RefreshVisibleHighlights()
    {
        for (int i = 0; i < dg_csv_virtual.Items.Count; i++)
        {
            if (dg_csv_virtual.ItemContainerGenerator.ContainerFromIndex(i) is DataGridRow row)
            {
                ApplyHighlightToRow(row);
            }
        }
    }

    private void OnToggleHighlightCellsClick(object sender, RoutedEventArgs e) => ToggleHighlightSelectedCells();

    private void ToggleHighlightSelectedCells()
    {
        if (_csvSource is null || dg_csv_virtual.SelectedCells.Count == 0) return;

        var coords = dg_csv_virtual.SelectedCells
            .Where(c => c.Item is CsvRowProxy && c.Column is not null)
            .Select(c => new CsvCellCoord(((CsvRowProxy)c.Item).RowIndex, c.Column.DisplayIndex))
            .Distinct()
            .ToList();

        if (coords.Count == 0) return;

        string selectedHex = HighlightBrushHelper.GetSelectedColorHex(cmb_csv_highlight_color);
        bool allSameColor = coords.All(c =>
            _highlightedCells.TryGetValue(c, out string? existing) &&
            string.Equals(existing, selectedHex, StringComparison.OrdinalIgnoreCase));

        foreach (var coord in coords)
        {
            if (allSameColor) _highlightedCells.Remove(coord);
            else _highlightedCells[coord] = selectedHex;
        }

        SaveHighlights();
        RefreshVisibleHighlights();
        StatusChanged?.Invoke(this, allSameColor
            ? $"Removed highlight from {coords.Count} cell(s)"
            : $"Highlighted {coords.Count} cell(s) ({PinnedFileHighlightPalette.GetDisplayName(selectedHex)})");
    }

    private void OnToggleHighlightRowsClick(object sender, RoutedEventArgs e)
    {
        if (_csvSource is null || dg_csv_virtual.SelectedCells.Count == 0) return;

        var rowIndices = dg_csv_virtual.SelectedCells
            .Where(c => c.Item is CsvRowProxy)
            .Select(c => ((CsvRowProxy)c.Item).RowIndex)
            .Distinct()
            .ToList();

        if (rowIndices.Count == 0) return;

        string selectedHex = HighlightBrushHelper.GetSelectedColorHex(cmb_csv_highlight_color);
        bool allSameColor = rowIndices.All(r =>
            _highlightedRows.TryGetValue(r, out string? existing) &&
            string.Equals(existing, selectedHex, StringComparison.OrdinalIgnoreCase));

        foreach (int r in rowIndices)
        {
            if (allSameColor) _highlightedRows.Remove(r);
            else _highlightedRows[r] = selectedHex;
        }

        SaveHighlights();
        RefreshVisibleHighlights();
        StatusChanged?.Invoke(this, allSameColor
            ? $"Removed highlight from {rowIndices.Count} row(s)"
            : $"Highlighted {rowIndices.Count} row(s) ({PinnedFileHighlightPalette.GetDisplayName(selectedHex)})");
    }

    private void OnClearHighlightsClick(object sender, RoutedEventArgs e)
    {
        _highlightedRows.Clear();
        _highlightedCells.Clear();
        SaveHighlights();
        RefreshVisibleHighlights();
        StatusChanged?.Invoke(this, "Cleared all CSV highlights");
    }

    private void SaveHighlights()
    {
        if (_csvSource is null || _appData is null) return;
        _appData.SaveCsvHighlights(_csvSource.FilePath, new CsvHighlightData
        {
            HighlightedRows = [.. _highlightedRows.Keys],
            HighlightedCells = [.. _highlightedCells.Keys],
            HighlightedRowColors = _highlightedRows
                .Where(kvp => !string.IsNullOrWhiteSpace(kvp.Value))
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value),
            HighlightedCellColors = _highlightedCells
                .Where(kvp => !string.IsNullOrWhiteSpace(kvp.Value))
                .Select(kvp => new CsvColoredCell(kvp.Key.RowIndex, kvp.Key.ColumnIndex, kvp.Value))
                .ToList()
        });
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
        else if (e.Key == Key.H && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            ToggleHighlightSelectedCells();
            e.Handled = true;
        }
    }

    private void OnSelectedCellsChanged(object sender, SelectedCellsChangedEventArgs e)
    {
        if (_csvSource is null) return;
        var stats = _csvSource.GetCacheStats();
        StatusChanged?.Invoke(this, $"Selected {dg_csv_virtual.SelectedCells.Count:N0} cell(s) | Row Cache: {stats.CachedPages}/{stats.Capacity} ({stats.HitRate:P0} hit)");
    }

    private static T? FindVisualParent<T>(DependencyObject child) where T : DependencyObject =>
        VisualTreeSearch.FindVisualParent<T>(child);

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject =>
        VisualTreeSearch.FindVisualChild<T>(parent);

    private static string TruncatePreview(string value)
    {
        string singleLine = value.Replace("\r", " ").Replace("\n", " ");
        return singleLine.Length <= 40 ? singleLine : singleLine[..37] + "...";
    }
}
