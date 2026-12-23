using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Files;

namespace TinyFileViewer.Presentation.Controls;

public partial class XlsxViewerControl : UserControl, IDocumentViewerControl
{
    private sealed record XlsxRowProxy(int RowIndex, string[] Values);

    private XlsxWorkbookData? _workbook;
    private IClipboardService? _clipboard;
    private IAppDataStore? _appData;
    private int _activeSheetIndex;
    private double _zoom = 1.0;

    private readonly Dictionary<int, string> _highlightedRows = [];
    private readonly Dictionary<CsvCellCoord, string> _highlightedCells = [];

    public bool ClickToCopyEnabled { get; set; }

    public event EventHandler<string>? StatusChanged;

    public XlsxViewerControl()
    {
        InitializeComponent();
        HighlightBrushHelper.PopulateColorSelector(cmb_xlsx_highlight_color);
    }

    public void LoadWorkbook(XlsxWorkbookData workbook, IClipboardService clipboard, IAppDataStore? appData = null)
    {
        _workbook = workbook;
        _clipboard = clipboard;
        _appData = appData;
        _activeSheetIndex = 0;

        RenderSheetTabs();
        RenderActiveSheet();
    }

    public void RefreshTheme()
    {
        RenderSheetTabs();
        RefreshVisibleHighlights();
    }

    private XlsxSheetData? GetActiveSheet()
    {
        if (_workbook is null || _workbook.Sheets.Count == 0) return null;
        return _workbook.Sheets[Math.Clamp(_activeSheetIndex, 0, _workbook.Sheets.Count - 1)];
    }

    private void LoadHighlightsForActiveSheet()
    {
        _highlightedRows.Clear();
        _highlightedCells.Clear();

        var sheet = GetActiveSheet();
        if (_workbook is null || sheet is null || _appData is null) return;

        var saved = _appData.GetXlsxHighlights(_workbook.FilePath, sheet.Name);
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

    private void SaveHighlightsForActiveSheet()
    {
        var sheet = GetActiveSheet();
        if (_workbook is null || sheet is null || _appData is null) return;

        _appData.SaveXlsxHighlights(_workbook.FilePath, sheet.Name, new CsvHighlightData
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

    private void RenderSheetTabs()
    {
        sp_xlsx_sheets.Children.Clear();
        if (_workbook is null) return;

        for (int i = 0; i < _workbook.Sheets.Count; i++)
        {
            int index = i;
            var sheet = _workbook.Sheets[i];
            bool isActive = i == _activeSheetIndex;

            var btn = new Button
            {
                Content = $"{sheet.Name} ({sheet.Rows.Count:N0})",
                Style = (Style)FindResource(isActive ? "sc_btn_primary" : "sc_btn"),
                Tag = isActive ? "sc_btn_primary" : "sc_btn",
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(0, 0, 6, 0)
            };
            btn.Click += (_, _) =>
            {
                _activeSheetIndex = index;
                RenderSheetTabs();
                RenderActiveSheet();
            };
            sp_xlsx_sheets.Children.Add(btn);
        }
    }

    private void RenderActiveSheet()
    {
        var sheet = GetActiveSheet();
        if (_workbook is null || sheet is null) return;

        LoadHighlightsForActiveSheet();

        bool firstRowHeader = chk_xlsx_first_row_header.IsChecked == true;
        string filter = txt_xlsx_search.Text.Trim();

        dg_xlsx_grid.Columns.Clear();

        int startRow = 0;
        string[]? headerRow = null;
        if (firstRowHeader && sheet.Rows.Count > 0)
        {
            headerRow = sheet.Rows[0];
            startRow = 1;
        }

        int colCount = sheet.ColumnCount;
        for (int i = 0; i < colCount; i++)
        {
            string headerText = headerRow is not null && i < headerRow.Length && !string.IsNullOrWhiteSpace(headerRow[i])
                ? headerRow[i]
                : XlsxWorkbookReader.FormatColumnLetters(i);

            var col = new DataGridTextColumn
            {
                Header = headerText.Replace("_", "__"),
                Binding = new Binding($"Values[{i}]") { Mode = BindingMode.OneWay },
                Width = new DataGridLength(1, DataGridLengthUnitType.Auto),
                MaxWidth = 360
            };
            dg_xlsx_grid.Columns.Add(col);
        }

        var rowProxies = new List<XlsxRowProxy>(Math.Max(0, sheet.Rows.Count - startRow));
        for (int r = startRow; r < sheet.Rows.Count; r++)
        {
            string[] values = sheet.Rows[r];
            if (!string.IsNullOrEmpty(filter) &&
                !values.Any(cell => cell.Contains(filter, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }
            rowProxies.Add(new XlsxRowProxy(r, values));
        }

        dg_xlsx_grid.ItemsSource = rowProxies;
        lbl_xlsx_info.Text = $"Sheet {_activeSheetIndex + 1}/{_workbook.Sheets.Count} | {rowProxies.Count:N0} rows × {colCount} cols";
        StatusChanged?.Invoke(this, $"Viewing '{sheet.Name}' ({rowProxies.Count:N0} rows × {colCount} cols)");
    }

    private void OnLoadingRow(object? sender, DataGridRowEventArgs e)
    {
        if (e.Row.Item is XlsxRowProxy proxy)
        {
            e.Row.Header = (proxy.RowIndex + 1).ToString();
            e.Row.Loaded -= OnRowLoaded;
            e.Row.Loaded += OnRowLoaded;
            ApplyHighlightToRow(e.Row);
        }
    }

    private void OnRowLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is DataGridRow row)
        {
            ApplyHighlightToRow(row);
        }
    }

    private void ApplyHighlightToRow(DataGridRow row)
    {
        if (row.Item is not XlsxRowProxy proxy) return;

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

        for (int i = 0; i < dg_xlsx_grid.Columns.Count; i++)
        {
            var col = dg_xlsx_grid.Columns[i];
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
        for (int i = 0; i < dg_xlsx_grid.Items.Count; i++)
        {
            if (dg_xlsx_grid.ItemContainerGenerator.ContainerFromIndex(i) is DataGridRow row)
            {
                ApplyHighlightToRow(row);
            }
        }
    }

    private void OnToggleHighlightCellsClick(object sender, RoutedEventArgs e) => ToggleHighlightSelectedCells();

    private void ToggleHighlightSelectedCells()
    {
        if (_workbook is null || dg_xlsx_grid.SelectedCells.Count == 0) return;

        var coords = dg_xlsx_grid.SelectedCells
            .Where(c => c.Item is XlsxRowProxy && c.Column is not null)
            .Select(c => new CsvCellCoord(((XlsxRowProxy)c.Item).RowIndex, c.Column.DisplayIndex))
            .Distinct()
            .ToList();

        if (coords.Count == 0) return;

        string selectedHex = HighlightBrushHelper.GetSelectedColorHex(cmb_xlsx_highlight_color);
        bool allSameColor = coords.All(c =>
            _highlightedCells.TryGetValue(c, out string? existing) &&
            string.Equals(existing, selectedHex, StringComparison.OrdinalIgnoreCase));

        foreach (var coord in coords)
        {
            if (allSameColor) _highlightedCells.Remove(coord);
            else _highlightedCells[coord] = selectedHex;
        }

        SaveHighlightsForActiveSheet();
        RefreshVisibleHighlights();
        StatusChanged?.Invoke(this, allSameColor
            ? $"Removed highlight from {coords.Count} cell(s)"
            : $"Highlighted {coords.Count} cell(s) ({PinnedFileHighlightPalette.GetDisplayName(selectedHex)})");
    }

    private void OnToggleHighlightRowsClick(object sender, RoutedEventArgs e)
    {
        if (_workbook is null || dg_xlsx_grid.SelectedCells.Count == 0) return;

        var rowIndices = dg_xlsx_grid.SelectedCells
            .Where(c => c.Item is XlsxRowProxy)
            .Select(c => ((XlsxRowProxy)c.Item).RowIndex)
            .Distinct()
            .ToList();

        if (rowIndices.Count == 0) return;

        string selectedHex = HighlightBrushHelper.GetSelectedColorHex(cmb_xlsx_highlight_color);
        bool allSameColor = rowIndices.All(r =>
            _highlightedRows.TryGetValue(r, out string? existing) &&
            string.Equals(existing, selectedHex, StringComparison.OrdinalIgnoreCase));

        foreach (int r in rowIndices)
        {
            if (allSameColor) _highlightedRows.Remove(r);
            else _highlightedRows[r] = selectedHex;
        }

        SaveHighlightsForActiveSheet();
        RefreshVisibleHighlights();
        StatusChanged?.Invoke(this, allSameColor
            ? $"Removed highlight from {rowIndices.Count} row(s)"
            : $"Highlighted {rowIndices.Count} row(s) ({PinnedFileHighlightPalette.GetDisplayName(selectedHex)})");
    }

    private void OnClearHighlightsClick(object sender, RoutedEventArgs e)
    {
        _highlightedRows.Clear();
        _highlightedCells.Clear();
        SaveHighlightsForActiveSheet();
        RefreshVisibleHighlights();
        StatusChanged?.Invoke(this, "Cleared highlights for active sheet");
    }

    private void OnFirstRowHeaderChanged(object sender, RoutedEventArgs e) => RenderActiveSheet();

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e) => RenderActiveSheet();

    private void OnZoomOutClick(object sender, RoutedEventArgs e) => ApplyZoom(_zoom - 0.1);

    private void OnZoomInClick(object sender, RoutedEventArgs e) => ApplyZoom(_zoom + 0.1);

    private void OnZoomResetClick(object sender, RoutedEventArgs e) => ApplyZoom(1.0);

    private void ApplyZoom(double targetZoom)
    {
        _zoom = Math.Clamp(targetZoom, 0.6, 2.5);
        dg_xlsx_grid.FontSize = 12.5 * _zoom;
        lbl_xlsx_zoom.Text = $"{Math.Round(_zoom * 100)}%";
    }

    private void OnGridPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            e.Handled = true;
            ApplyZoom(_zoom + (e.Delta > 0 ? 0.1 : -0.1));
        }
    }

    private void OnGridPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.H && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            ToggleHighlightSelectedCells();
            e.Handled = true;
        }
    }

    private void OnGridSelectedCellsChanged(object sender, SelectedCellsChangedEventArgs e)
    {
        if (dg_xlsx_grid.SelectedCells.Count == 0) return;

        var cellInfo = dg_xlsx_grid.SelectedCells[0];
        if (cellInfo.Item is XlsxRowProxy proxy)
        {
            int colIndex = cellInfo.Column.DisplayIndex;
            if (colIndex >= 0 && colIndex < proxy.Values.Length)
            {
                string val = proxy.Values[colIndex];
                if (ClickToCopyEnabled && _clipboard is not null)
                {
                    _clipboard.SetText(val);
                    StatusChanged?.Invoke(this, $"Copied cell: {Truncate(val, 60)}");
                }
                else
                {
                    StatusChanged?.Invoke(this, $"Cell [{XlsxWorkbookReader.FormatColumnLetters(colIndex)}{proxy.RowIndex + 1}]: {Truncate(val, 80)}");
                }
            }
        }
    }

    private void OnCopyCellClick(object sender, RoutedEventArgs e)
    {
        if (_clipboard is null || dg_xlsx_grid.SelectedCells.Count == 0) return;

        var cellInfo = dg_xlsx_grid.SelectedCells[0];
        if (cellInfo.Item is XlsxRowProxy proxy)
        {
            int colIndex = cellInfo.Column.DisplayIndex;
            if (colIndex >= 0 && colIndex < proxy.Values.Length)
            {
                _clipboard.SetText(proxy.Values[colIndex]);
                StatusChanged?.Invoke(this, "Copied cell to clipboard");
            }
        }
    }

    private void OnCopyRowClick(object sender, RoutedEventArgs e)
    {
        if (_clipboard is null || dg_xlsx_grid.SelectedCells.Count == 0) return;

        var cellInfo = dg_xlsx_grid.SelectedCells[0];
        if (cellInfo.Item is XlsxRowProxy proxy)
        {
            string tsv = string.Join("\t", proxy.Values);
            _clipboard.SetText(tsv);
            StatusChanged?.Invoke(this, "Copied row to clipboard");
        }
    }

    private static string Truncate(string text, int maxLength)
        => text.Length <= maxLength ? text : text[..maxLength] + "…";
}
