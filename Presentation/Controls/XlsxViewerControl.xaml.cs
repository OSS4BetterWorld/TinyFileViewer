using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Services;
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
    private bool _isResettingSearch;
    private readonly LatestSearchRunner _searchRunner = new();
    private string[] _activeHeaders = [];
    private int _activeStartRow;

    private readonly Dictionary<int, string> _highlightedRows = [];
    private readonly Dictionary<int, string> _highlightedColumns = [];
    private readonly Dictionary<CsvCellCoord, string> _highlightedCells = [];
    private TabularViewConfig _workbookViewConfig = new();
    private TabularViewConfig _viewConfig = new();
    private readonly HashSet<int> _hiddenColumns = [];
    private readonly HashSet<int> _excludedColumns = [];
    private HashSet<int> _emptyColumns = [];
    private int? _cellFilterColumnIndex;
    private HashSet<string>? _cellFilterValues;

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
        _workbookViewConfig = _appData?.GetXlsxViewConfig(workbook.FilePath, string.Empty) ?? new TabularViewConfig();
        _activeSheetIndex = FindFirstVisibleSheetIndex();

        RenderSheetTabs();
        RenderActiveSheet();
    }

    public void UpdateFilePath(string newFilePath)
    {
        if (_workbook is not null && !string.IsNullOrWhiteSpace(newFilePath))
        {
            _workbook = _workbook with { FilePath = newFilePath };
        }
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
        _highlightedColumns.Clear();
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
        foreach (int c in saved.HighlightedColumns)
        {
            _highlightedColumns[c] = saved.HighlightedColumnColors.TryGetValue(c, out string? hex) ? hex : string.Empty;
        }
        foreach (var kvp in saved.HighlightedColumnColors)
        {
            _highlightedColumns[kvp.Key] = kvp.Value;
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
            HighlightedColumns = [.. _highlightedColumns.Keys],
            HighlightedCells = [.. _highlightedCells.Keys],
            HighlightedRowColors = _highlightedRows
                .Where(kvp => !string.IsNullOrWhiteSpace(kvp.Value))
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value),
            HighlightedColumnColors = _highlightedColumns
                .Where(kvp => !string.IsNullOrWhiteSpace(kvp.Value))
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value),
            HighlightedCellColors = _highlightedCells
                .Where(kvp => !string.IsNullOrWhiteSpace(kvp.Value))
                .Select(kvp => new CsvColoredCell(kvp.Key.RowIndex, kvp.Key.ColumnIndex, kvp.Value))
                .ToList()
        });
    }

    private int FindFirstVisibleSheetIndex()
    {
        if (_workbook is null || _workbook.Sheets.Count == 0) return 0;
        for (int i = 0; i < _workbook.Sheets.Count; i++)
        {
            if (TabularDisplayRangeService.IsSheetVisible(_workbook.Sheets[i].Name, _workbookViewConfig))
            {
                return i;
            }
        }
        return 0;
    }

    private void SaveWorkbookViewConfig()
    {
        if (_workbook is null) return;
        _appData?.SaveXlsxViewConfig(_workbook.FilePath, string.Empty, _workbookViewConfig);
    }

    private void RenderSheetTabs()
    {
        sp_xlsx_sheets.Children.Clear();
        if (_workbook is null) return;

        for (int i = 0; i < _workbook.Sheets.Count; i++)
        {
            int index = i;
            var sheet = _workbook.Sheets[i];
            if (!TabularDisplayRangeService.IsSheetVisible(sheet.Name, _workbookViewConfig))
            {
                continue;
            }

            bool isActive = i == _activeSheetIndex;
            var btn = new Button
            {
                Content = $"{sheet.Name} ({sheet.Rows.Count:N0})",
                Style = (Style)FindResource(isActive ? "sc_btn_primary" : "sc_btn"),
                Tag = isActive ? "sc_btn_primary" : "sc_btn",
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(0, 0, 6, 0)
            };

            var tabMenu = new ContextMenu();
            var hideItem = new MenuItem { Header = $"Hide Sheet '{sheet.Name}'" };
            hideItem.Click += (_, _) => ToggleSheetHidden(sheet.Name, hide: true);
            tabMenu.Items.Add(hideItem);

            var excludeItem = new MenuItem { Header = $"Exclude Sheet '{sheet.Name}' (Always Hide)" };
            excludeItem.Click += (_, _) => ExcludeSheet(sheet.Name);
            tabMenu.Items.Add(excludeItem);

            tabMenu.Items.Add(new Separator());
            var deleteItem = new MenuItem { Header = $"Delete Sheet '{sheet.Name}'…" };
            deleteItem.Click += (_, _) => DeleteSheet(sheet.Name);
            tabMenu.Items.Add(deleteItem);

            btn.ContextMenu = tabMenu;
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

        _searchRunner.Cancel();
        LoadHighlightsForActiveSheet();
        LoadViewConfigForActiveSheet(sheet);

        bool firstRowHeader = chk_xlsx_first_row_header.IsChecked == true;

        dg_xlsx_grid.Columns.Clear();

        int startRow = 0;
        string[]? headerRow = null;
        if (firstRowHeader && sheet.Rows.Count > 0)
        {
            headerRow = sheet.Rows[0];
            startRow = 1;
        }

        int colCount = sheet.ColumnCount;
        var resolvedHeaders = new string[colCount];
        for (int i = 0; i < colCount; i++)
        {
            string headerText = headerRow is not null && i < headerRow.Length && !string.IsNullOrWhiteSpace(headerRow[i])
                ? headerRow[i]
                : XlsxWorkbookReader.FormatColumnLetters(i);
            resolvedHeaders[i] = headerText;

            var col = new DataGridTextColumn
            {
                Header = headerText.Replace("_", "__"),
                Binding = new Binding($"Values[{i}]") { Mode = BindingMode.OneWay },
                Width = new DataGridLength(1, DataGridLengthUnitType.Auto),
                MaxWidth = 360
            };
            dg_xlsx_grid.Columns.Add(col);
        }

        _activeHeaders = resolvedHeaders;
        _activeStartRow = startRow;
        _cellFilterColumnIndex = null;
        _cellFilterValues = null;
        _emptyColumns = TabularDisplayRangeService.FindEmptyColumns(
            Math.Max(0, sheet.Rows.Count - startRow),
            colCount,
            idx => sheet.Rows[startRow + idx]);

        ApplyColumnHeaderHighlights();
        _ = ApplyXlsxFilterAsync();
    }

    private async Task ApplyXlsxFilterAsync()
    {
        var workbook = _workbook;
        var sheet = GetActiveSheet();
        if (workbook is null || sheet is null) return;

        int sheetIndex = _activeSheetIndex;
        int startRow = _activeStartRow;
        string[] headers = _activeHeaders;
        int colCount = sheet.ColumnCount;
        int dataRowCount = Math.Max(0, sheet.Rows.Count - startRow);

        string filter = txt_xlsx_search.Text;
        if (btn_xlsx_search_clear is not null)
        {
            btn_xlsx_search_clear.Visibility = !string.IsNullOrEmpty(filter) ? Visibility.Visible : Visibility.Collapsed;
        }

        SearchFilterMode mode = GetXlsxFilterMode();
        TabularFilterTarget target = GetXlsxFilterTarget();
        bool multiMatch = chk_xlsx_multi_match?.IsChecked == true;
        SearchMatchLogic matchLogic = GetXlsxMatchLogic();
        StringComparison comparison = chk_xlsx_match_case?.IsChecked == true
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;
        IReadOnlyList<string> terms = TextSearchService.ParseSearchTerms(filter, multiMatch, comparison);
        bool hasQuery = terms.Count > 0;

        if (!hasQuery || mode == SearchFilterMode.All)
        {
            _searchRunner.Cancel();
            int visibleColCountAll = ApplyColumnVisibility(colCount, null);
            int[]? rangedRows = TabularDisplayRangeService.ApplyRowRange(null, dataRowCount, _viewConfig);
            rangedRows = ApplyCellValueFilter(sheet, startRow, dataRowCount, rangedRows);
            List<XlsxRowProxy> allRows;
            if (rangedRows is not null)
            {
                allRows = new List<XlsxRowProxy>(rangedRows.Length);
                foreach (int dataIdx in rangedRows)
                {
                    int sheetRowIndex = startRow + dataIdx;
                    allRows.Add(new XlsxRowProxy(sheetRowIndex, sheet.Rows[sheetRowIndex]));
                }
            }
            else
            {
                allRows = new List<XlsxRowProxy>(dataRowCount);
                for (int r = startRow; r < sheet.Rows.Count; r++)
                {
                    allRows.Add(new XlsxRowProxy(r, sheet.Rows[r]));
                }
            }
            dg_xlsx_grid.ItemsSource = allRows;
            UpdateXlsxInfoBadge(sheet, sheetIndex, workbook.Sheets.Count, allRows.Count, dataRowCount, visibleColCountAll, colCount);
            StatusChanged?.Invoke(this, $"Sheet '{sheet.Name}' | Total Rows: {dataRowCount:N0} | Showing: {allRows.Count:N0} rows × {visibleColCountAll}/{colCount} cols");
            return;
        }

        lbl_xlsx_info.Text = "Searching…";

        var (completed, result) = await _searchRunner.RunAsync(token =>
            TabularFilterService.Evaluate(
                headers,
                dataRowCount,
                colCount,
                idx => sheet.Rows[startRow + idx],
                terms,
                mode,
                target,
                matchLogic,
                comparison,
                cancellationToken: token));

        if (!completed || result is null || !ReferenceEquals(GetActiveSheet(), sheet))
        {
            return;
        }

        HashSet<int>? visibleColSet = result.VisibleColumnIndices is not null
            ? [.. result.VisibleColumnIndices]
            : null;
        int visibleColCount = ApplyColumnVisibility(colCount, visibleColSet);

        int[]? effectiveRows = TabularDisplayRangeService.ApplyRowRange(result.VisibleRowIndices, dataRowCount, _viewConfig);
        effectiveRows = ApplyCellValueFilter(sheet, startRow, dataRowCount, effectiveRows);
        List<XlsxRowProxy> rowProxies;
        if (effectiveRows is not null)
        {
            rowProxies = new List<XlsxRowProxy>(effectiveRows.Length);
            foreach (int dataIdx in effectiveRows)
            {
                int sheetRowIndex = startRow + dataIdx;
                rowProxies.Add(new XlsxRowProxy(sheetRowIndex, sheet.Rows[sheetRowIndex]));
            }
        }
        else
        {
            rowProxies = new List<XlsxRowProxy>(dataRowCount);
            for (int r = startRow; r < sheet.Rows.Count; r++)
            {
                rowProxies.Add(new XlsxRowProxy(r, sheet.Rows[r]));
            }
        }

        dg_xlsx_grid.ItemsSource = rowProxies;
        int visibleRowCount = rowProxies.Count;
        UpdateXlsxInfoBadge(sheet, sheetIndex, workbook.Sheets.Count, visibleRowCount, result.TotalRows, visibleColCount, result.TotalColumns);

        string modeLabel = mode == SearchFilterMode.IncludeOnly ? "Included" : "Excluded";
        string targetLabel = target == TabularFilterTarget.Columns ? "column(s)" : "row(s)";
        StatusChanged?.Invoke(
            this,
            $"{modeLabel} {targetLabel} matching '{filter}' in '{sheet.Name}' — Total Rows: {result.TotalRows:N0} | Showing: {visibleRowCount:N0}/{result.TotalRows:N0} rows × {visibleColCount}/{result.TotalColumns} cols");
    }

    private void UpdateXlsxInfoBadge(
        XlsxSheetData sheet,
        int sheetIndex,
        int totalSheets,
        int visibleRows,
        int totalRows,
        int visibleCols,
        int totalCols)
    {
        string rowPart = visibleRows == totalRows ? $"{visibleRows:N0} rows" : $"{visibleRows:N0}/{totalRows:N0} rows";
        string colPart = visibleCols == totalCols ? $"{visibleCols} cols" : $"{visibleCols}/{totalCols} cols";
        int emptyHidden = _viewConfig.AutoHideEmptyColumns
            ? _emptyColumns.Count(c => !_hiddenColumns.Contains(c) && !_excludedColumns.Contains(c))
            : 0;
        string cfgSummary = TabularDisplayRangeService.FormatConfigSummary(_viewConfig, emptyHidden);
        if (_cellFilterColumnIndex.HasValue && _cellFilterValues is not null)
        {
            string cellTag = $"Cell filter ({_cellFilterValues.Count})";
            cfgSummary = string.IsNullOrEmpty(cfgSummary) ? cellTag : $"{cfgSummary} | {cellTag}";
        }
        lbl_xlsx_info.Text = string.IsNullOrEmpty(cfgSummary)
            ? $"Sheet {sheetIndex + 1}/{totalSheets} | {rowPart} × {colPart}"
            : $"Sheet {sheetIndex + 1}/{totalSheets} | {rowPart} × {colPart} | {cfgSummary}";
    }

    private int[]? ApplyCellValueFilter(XlsxSheetData sheet, int startRow, int dataRowCount, int[]? currentRows)
    {
        if (!_cellFilterColumnIndex.HasValue || _cellFilterValues is null)
        {
            return currentRows;
        }

        return TabularCellValueFilterService.FilterRowsByColumnValues(
            dataRowCount,
            _cellFilterColumnIndex.Value,
            idx => sheet.Rows[startRow + idx],
            _cellFilterValues,
            currentRows);
    }

    private void LoadViewConfigForActiveSheet(XlsxSheetData sheet)
    {
        _hiddenColumns.Clear();
        _excludedColumns.Clear();
        _viewConfig = _workbook is not null && _appData is not null
            ? _appData.GetXlsxViewConfig(_workbook.FilePath, sheet.Name)
            : new TabularViewConfig();

        foreach (int colIdx in _viewConfig.HiddenColumns)
        {
            if (colIdx >= 0 && colIdx < sheet.ColumnCount)
            {
                _hiddenColumns.Add(colIdx);
            }
        }
        foreach (int colIdx in _viewConfig.ExcludedColumns)
        {
            if (colIdx >= 0 && colIdx < sheet.ColumnCount)
            {
                _excludedColumns.Add(colIdx);
            }
        }
        if (chk_xlsx_hide_empty_cols is not null)
        {
            chk_xlsx_hide_empty_cols.IsChecked = _viewConfig.AutoHideEmptyColumns;
        }
    }

    private void SaveViewConfigForActiveSheet()
    {
        var sheet = GetActiveSheet();
        if (_workbook is null || sheet is null) return;
        _viewConfig.HiddenColumns = [.. _hiddenColumns.Order()];
        _viewConfig.ExcludedColumns = [.. _excludedColumns.Order()];
        _appData?.SaveXlsxViewConfig(_workbook.FilePath, sheet.Name, _viewConfig);
    }

    private int ApplyColumnVisibility(int totalColumns, IReadOnlySet<int>? filterVisibleCols)
    {
        int visibleCount = 0;
        for (int i = 0; i < dg_xlsx_grid.Columns.Count; i++)
        {
            bool visible = TabularDisplayRangeService.IsColumnVisible(
                i,
                totalColumns,
                _viewConfig,
                _hiddenColumns,
                filterVisibleCols,
                _excludedColumns,
                _emptyColumns);
            dg_xlsx_grid.Columns[i].Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (visible) visibleCount++;
        }
        return visibleCount;
    }

    private void OnAutoHideEmptyColsChanged(object sender, RoutedEventArgs e)
    {
        if (GetActiveSheet() is null) return;
        _viewConfig.AutoHideEmptyColumns = chk_xlsx_hide_empty_cols.IsChecked == true;
        SaveViewConfigForActiveSheet();
        _ = ApplyXlsxFilterAsync();
    }

    private void ToggleSheetHidden(string sheetName, bool hide)
    {
        if (_workbook is null) return;

        if (hide)
        {
            if (!_workbookViewConfig.HiddenSheets.Any(s => string.Equals(s, sheetName, StringComparison.OrdinalIgnoreCase)))
            {
                _workbookViewConfig.HiddenSheets.Add(sheetName);
            }
        }
        else
        {
            _workbookViewConfig.HiddenSheets.RemoveAll(s => string.Equals(s, sheetName, StringComparison.OrdinalIgnoreCase));
        }

        SaveWorkbookViewConfig();
        if (hide && string.Equals(GetActiveSheet()?.Name, sheetName, StringComparison.OrdinalIgnoreCase))
        {
            _activeSheetIndex = FindFirstVisibleSheetIndex();
            RenderActiveSheet();
        }
        RenderSheetTabs();
        StatusChanged?.Invoke(this, hide ? $"Hid sheet '{sheetName}'" : $"Showing sheet '{sheetName}'");
    }

    private void ExcludeSheet(string sheetName)
    {
        if (_workbook is null) return;
        if (!_workbookViewConfig.ExcludedSheets.Any(s => string.Equals(s, sheetName, StringComparison.OrdinalIgnoreCase)))
        {
            _workbookViewConfig.ExcludedSheets.Add(sheetName);
        }
        SaveWorkbookViewConfig();
        if (string.Equals(GetActiveSheet()?.Name, sheetName, StringComparison.OrdinalIgnoreCase))
        {
            _activeSheetIndex = FindFirstVisibleSheetIndex();
            RenderActiveSheet();
        }
        RenderSheetTabs();
        StatusChanged?.Invoke(this, $"Excluded sheet '{sheetName}' (always hidden for this file)");
    }

    private void DeleteSheet(string sheetName)
    {
        if (_workbook is null) return;
        if (_workbook.Sheets.Count <= 1)
        {
            MessageBox.Show("Cannot delete the last remaining sheet in the workbook.", "Delete Sheet", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var (mode, targetPath) = TabularDeleteSaveHelper.PromptDeleteSaveTarget(
            _workbook.FilePath,
            $"Delete sheet '{sheetName}' from workbook?",
            "Excel Workbook (*.xlsx)|*.xlsx");

        if (mode == TabularSaveMode.Cancel || string.IsNullOrEmpty(targetPath)) return;

        try
        {
            var remaining = TabularFileMutationService.RemoveSheet(_workbook.Sheets, sheetName);
            XlsxWorkbookWriter.WriteWorkbook(targetPath, remaining);

            if (mode == TabularSaveMode.Overwrite)
            {
                _workbook = new XlsxWorkbookData(_workbook.FilePath, remaining);
                _activeSheetIndex = Math.Clamp(_activeSheetIndex, 0, remaining.Count - 1);
                RenderSheetTabs();
                RenderActiveSheet();
                StatusChanged?.Invoke(this, $"Deleted sheet '{sheetName}' and overwrote {Path.GetFileName(targetPath)}");
            }
            else
            {
                StatusChanged?.Invoke(this, $"Deleted sheet '{sheetName}' and saved to {Path.GetFileName(targetPath)}");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            MessageBox.Show($"Failed to save workbook:\n{ex.Message}", "Delete Sheet Error", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusChanged?.Invoke(this, $"Delete sheet failed: {ex.Message}");
        }
    }

    private void OnSheetsMenuClick(object sender, RoutedEventArgs e)
    {
        if (_workbook is null || sender is not Button btn) return;

        var menu = new ContextMenu();
        var showAll = new MenuItem { Header = "Show All Sheets (except excluded)" };
        showAll.Click += (_, _) =>
        {
            _workbookViewConfig.HiddenSheets.Clear();
            SaveWorkbookViewConfig();
            RenderSheetTabs();
            StatusChanged?.Invoke(this, "Showing all non-excluded sheets");
        };
        menu.Items.Add(showAll);
        menu.Items.Add(new Separator());

        foreach (var sheet in _workbook.Sheets)
        {
            string sheetName = sheet.Name;
            bool isExcluded = _workbookViewConfig.ExcludedSheets.Any(s => string.Equals(s, sheetName, StringComparison.OrdinalIgnoreCase));
            bool isHidden = _workbookViewConfig.HiddenSheets.Any(s => string.Equals(s, sheetName, StringComparison.OrdinalIgnoreCase));
            string suffix = isExcluded ? " [Excluded]" : string.Empty;

            var item = new MenuItem
            {
                Header = $"{sheetName} ({sheet.Rows.Count:N0}){suffix}",
                IsCheckable = !isExcluded,
                IsChecked = !isExcluded && !isHidden,
                StaysOpenOnClick = true
            };

            if (isExcluded)
            {
                item.ToolTip = "Click to remove exclusion (restore sheet)";
                item.Click += (_, _) =>
                {
                    _workbookViewConfig.ExcludedSheets.RemoveAll(s => string.Equals(s, sheetName, StringComparison.OrdinalIgnoreCase));
                    SaveWorkbookViewConfig();
                    RenderSheetTabs();
                    StatusChanged?.Invoke(this, $"Restored excluded sheet '{sheetName}'");
                };
            }
            else
            {
                item.Click += (_, _) => ToggleSheetHidden(sheetName, hide: !item.IsChecked);
            }

            menu.Items.Add(item);
        }

        btn.ContextMenu = menu;
        menu.PlacementTarget = btn;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void OnColumnsMenuClick(object sender, RoutedEventArgs e)
    {
        var sheet = GetActiveSheet();
        if (sheet is null || sender is not Button btn) return;

        var menu = new ContextMenu();
        var showAll = new MenuItem { Header = "Show All Columns (except excluded)" };
        showAll.Click += (_, _) =>
        {
            _hiddenColumns.Clear();
            SaveViewConfigForActiveSheet();
            _ = ApplyXlsxFilterAsync();
            StatusChanged?.Invoke(this, $"Showing all non-excluded columns in '{sheet.Name}'");
        };
        menu.Items.Add(showAll);

        var hideAll = new MenuItem { Header = "Hide All Columns" };
        hideAll.Click += (_, _) =>
        {
            _hiddenColumns.Clear();
            for (int i = 0; i < sheet.ColumnCount; i++) _hiddenColumns.Add(i);
            SaveViewConfigForActiveSheet();
            _ = ApplyXlsxFilterAsync();
            StatusChanged?.Invoke(this, $"Hid all columns in '{sheet.Name}'");
        };
        menu.Items.Add(hideAll);
        menu.Items.Add(new Separator());

        for (int i = 0; i < sheet.ColumnCount; i++)
        {
            int colIdx = i;
            string colLetter = XlsxWorkbookReader.FormatColumnLetters(i);
            string header = i < _activeHeaders.Length ? _activeHeaders[i] : colLetter;
            bool isExcluded = _excludedColumns.Contains(colIdx);
            bool isEmpty = _viewConfig.AutoHideEmptyColumns && _emptyColumns.Contains(colIdx);
            string suffix = isExcluded ? " [Excluded]" : isEmpty ? " [Empty]" : string.Empty;

            var item = new MenuItem
            {
                Header = $"{colLetter}: {header}{suffix}",
                IsCheckable = !isExcluded,
                IsChecked = !isExcluded && !_hiddenColumns.Contains(colIdx) && !isEmpty,
                StaysOpenOnClick = true
            };

            if (isExcluded)
            {
                item.ToolTip = "Click to remove exclusion (restore column)";
                item.Click += (_, _) =>
                {
                    _excludedColumns.Remove(colIdx);
                    SaveViewConfigForActiveSheet();
                    _ = ApplyXlsxFilterAsync();
                    StatusChanged?.Invoke(this, $"Restored excluded column '{header}'");
                };
            }
            else
            {
                item.Click += (_, _) =>
                {
                    if (item.IsChecked) _hiddenColumns.Remove(colIdx);
                    else _hiddenColumns.Add(colIdx);
                    SaveViewConfigForActiveSheet();
                    _ = ApplyXlsxFilterAsync();
                };
            }

            menu.Items.Add(item);
        }

        btn.ContextMenu = menu;
        menu.PlacementTarget = btn;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void OnExcludeSelectedColumnsClick(object sender, RoutedEventArgs e)
    {
        if (GetActiveSheet() is null || dg_xlsx_grid.SelectedCells.Count == 0) return;

        var colIndices = dg_xlsx_grid.SelectedCells
            .Where(c => c.Column is not null)
            .Select(c => c.Column.DisplayIndex)
            .Distinct()
            .ToList();

        if (colIndices.Count == 0) return;

        foreach (int colIdx in colIndices)
        {
            _excludedColumns.Add(colIdx);
        }
        SaveViewConfigForActiveSheet();
        _ = ApplyXlsxFilterAsync();
        StatusChanged?.Invoke(this, $"Excluded {colIndices.Count} column(s) (always hidden for this sheet)");
    }

    private void OnDeleteSelectedColumnsClick(object sender, RoutedEventArgs e)
    {
        var sheet = GetActiveSheet();
        if (_workbook is null || sheet is null || dg_xlsx_grid.SelectedCells.Count == 0) return;

        var colIndices = dg_xlsx_grid.SelectedCells
            .Where(c => c.Column is not null)
            .Select(c => c.Column.DisplayIndex)
            .ToHashSet();

        if (colIndices.Count == 0) return;

        if (colIndices.Count >= sheet.ColumnCount)
        {
            MessageBox.Show("Cannot delete all columns. At least one column must remain.", "Delete Columns", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string names = string.Join(", ", colIndices.Order().Select(i => i < _activeHeaders.Length ? _activeHeaders[i] : XlsxWorkbookReader.FormatColumnLetters(i)));
        var (mode, targetPath) = TabularDeleteSaveHelper.PromptDeleteSaveTarget(
            _workbook.FilePath,
            $"Delete {colIndices.Count} column(s) from '{sheet.Name}': {names}?",
            "Excel Workbook (*.xlsx)|*.xlsx");

        if (mode == TabularSaveMode.Cancel || string.IsNullOrEmpty(targetPath)) return;

        try
        {
            var updatedSheet = TabularFileMutationService.RemoveColumnsFromSheet(sheet, colIndices);
            var updatedSheets = _workbook.Sheets
                .Select((s, idx) => idx == _activeSheetIndex ? updatedSheet : s)
                .ToList();

            XlsxWorkbookWriter.WriteWorkbook(targetPath, updatedSheets);

            if (mode == TabularSaveMode.Overwrite)
            {
                _workbook = new XlsxWorkbookData(_workbook.FilePath, updatedSheets);
                RenderSheetTabs();
                RenderActiveSheet();
                StatusChanged?.Invoke(this, $"Deleted {colIndices.Count} column(s) from '{sheet.Name}' and overwrote {Path.GetFileName(targetPath)}");
            }
            else
            {
                StatusChanged?.Invoke(this, $"Deleted {colIndices.Count} column(s) from '{sheet.Name}' and saved to {Path.GetFileName(targetPath)}");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            MessageBox.Show($"Failed to save workbook:\n{ex.Message}", "Delete Columns Error", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusChanged?.Invoke(this, $"Delete columns failed: {ex.Message}");
        }
    }

    private void OnFilterBySelectedCellsClick(object sender, RoutedEventArgs e)
    {
        if (GetActiveSheet() is null || dg_xlsx_grid.SelectedCells.Count == 0) return;

        var first = dg_xlsx_grid.SelectedCells.FirstOrDefault(c => c.Item is XlsxRowProxy && c.Column is not null);
        if (first.Item is not XlsxRowProxy || first.Column is null) return;

        int colIdx = first.Column.DisplayIndex;
        var selectedValues = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var cell in dg_xlsx_grid.SelectedCells)
        {
            if (cell.Item is XlsxRowProxy proxy && cell.Column is not null && cell.Column.DisplayIndex == colIdx)
            {
                selectedValues.Add(colIdx < proxy.Values.Length ? proxy.Values[colIdx] : string.Empty);
            }
        }

        _cellFilterColumnIndex = colIdx;
        _cellFilterValues = selectedValues;
        _ = ApplyXlsxFilterAsync();
    }

    private void OnFilterByColumnValuesClick(object sender, RoutedEventArgs e)
    {
        var sheet = GetActiveSheet();
        if (sheet is null || dg_xlsx_grid.SelectedCells.Count == 0) return;

        var first = dg_xlsx_grid.SelectedCells.FirstOrDefault(c => c.Column is not null);
        if (first.Column is null) return;

        int colIdx = first.Column.DisplayIndex;
        string colName = colIdx < _activeHeaders.Length ? _activeHeaders[colIdx] : XlsxWorkbookReader.FormatColumnLetters(colIdx);
        int dataRowCount = Math.Max(0, sheet.Rows.Count - _activeStartRow);

        IReadOnlyList<TabularValueCount> valueCounts = TabularCellValueFilterService.BuildValueCounts(
            dataRowCount,
            colIdx,
            idx => sheet.Rows[_activeStartRow + idx]);

        var preselected = _cellFilterColumnIndex == colIdx ? _cellFilterValues : null;
        var dialog = new TabularValueFilterDialog(colName, valueCounts, preselected)
        {
            Owner = Window.GetWindow(this)
        };

        if (dialog.ShowDialog() == true)
        {
            if (dialog.RemoveFilterRequested)
            {
                _cellFilterColumnIndex = null;
                _cellFilterValues = null;
            }
            else
            {
                _cellFilterColumnIndex = colIdx;
                _cellFilterValues = dialog.SelectedValues;
            }
            _ = ApplyXlsxFilterAsync();
        }
    }

    private void OnClearCellFilterClick(object sender, RoutedEventArgs e)
    {
        _cellFilterColumnIndex = null;
        _cellFilterValues = null;
        _ = ApplyXlsxFilterAsync();
    }

    private void OnHideSelectedColumnsClick(object sender, RoutedEventArgs e)
    {
        if (GetActiveSheet() is null || dg_xlsx_grid.SelectedCells.Count == 0) return;

        var colIndices = dg_xlsx_grid.SelectedCells
            .Where(c => c.Column is not null)
            .Select(c => c.Column.DisplayIndex)
            .Distinct()
            .ToList();

        if (colIndices.Count == 0) return;

        foreach (int colIdx in colIndices)
        {
            _hiddenColumns.Add(colIdx);
        }
        SaveViewConfigForActiveSheet();
        _ = ApplyXlsxFilterAsync();
        StatusChanged?.Invoke(this, $"Hid {colIndices.Count} column(s)");
    }

    private void OnShowAllColumnsClick(object sender, RoutedEventArgs e)
    {
        if (GetActiveSheet() is null) return;
        _hiddenColumns.Clear();
        SaveViewConfigForActiveSheet();
        _ = ApplyXlsxFilterAsync();
        StatusChanged?.Invoke(this, "Showing all columns");
    }

    private void OnConfigureRangeClick(object sender, RoutedEventArgs e)
    {
        var sheet = GetActiveSheet();
        if (_workbook is null || sheet is null) return;

        int dataRowCount = Math.Max(0, sheet.Rows.Count - _activeStartRow);
        string label = $"{System.IO.Path.GetFileName(_workbook.FilePath)} [{sheet.Name}]";
        var dialog = new TabularRangeDialog(label, dataRowCount, sheet.ColumnCount, _viewConfig)
        {
            Owner = Window.GetWindow(this)
        };

        if (dialog.ShowDialog() == true)
        {
            _viewConfig.StartRow = dialog.StartRow;
            _viewConfig.EndRow = dialog.EndRow;
            _viewConfig.StartColumn = dialog.StartColumn;
            _viewConfig.EndColumn = dialog.EndColumn;
            SaveViewConfigForActiveSheet();
            _ = ApplyXlsxFilterAsync();
            string summary = TabularDisplayRangeService.FormatConfigSummary(_viewConfig);
            StatusChanged?.Invoke(this, string.IsNullOrEmpty(summary) ? $"Reset display range for '{sheet.Name}' to all rows & columns" : $"Applied display range for '{sheet.Name}': {summary}");
        }
    }

    private SearchFilterMode GetXlsxFilterMode()
    {
        if (cmb_xlsx_search_filter_mode?.SelectedItem is ComboBoxItem item && item.Tag is string tag)
        {
            return tag switch
            {
                "IncludeOnly" => SearchFilterMode.IncludeOnly,
                "ExcludeOnly" => SearchFilterMode.ExcludeOnly,
                _ => SearchFilterMode.All
            };
        }

        return SearchFilterMode.IncludeOnly;
    }

    private TabularFilterTarget GetXlsxFilterTarget()
    {
        if (cmb_xlsx_search_filter_target?.SelectedItem is ComboBoxItem item && item.Tag is string tag)
        {
            return tag == "Columns" ? TabularFilterTarget.Columns : TabularFilterTarget.Rows;
        }

        return TabularFilterTarget.Rows;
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
                else if (_highlightedColumns.TryGetValue(col.DisplayIndex, out string? colHex))
                {
                    Brush? colBrush = HighlightBrushHelper.CreateHighlightBrush(colHex, this);
                    if (colBrush is not null)
                    {
                        cell.Background = colBrush;
                    }
                }
                else
                {
                    cell.ClearValue(Control.BackgroundProperty);
                }
            }
        }
    }

    private void ApplyColumnHeaderHighlights()
    {
        for (int i = 0; i < dg_xlsx_grid.Columns.Count; i++)
        {
            var col = dg_xlsx_grid.Columns[i];
            var style = new Style(typeof(DataGridColumnHeader), (Style)FindResource("sc_datagrid_column_header"));
            if (_highlightedColumns.TryGetValue(i, out string? colHex))
            {
                Brush? brush = HighlightBrushHelper.CreateHighlightBrush(colHex, this);
                if (brush is not null)
                {
                    style.Setters.Add(new Setter(Control.BackgroundProperty, brush));
                }
            }
            col.HeaderStyle = style;
        }
    }

    private void RefreshVisibleHighlights()
    {
        ApplyColumnHeaderHighlights();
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

    private void OnToggleHighlightColumnsClick(object sender, RoutedEventArgs e)
    {
        if (_workbook is null || dg_xlsx_grid.SelectedCells.Count == 0) return;

        var colIndices = dg_xlsx_grid.SelectedCells
            .Where(c => c.Column is not null)
            .Select(c => c.Column.DisplayIndex)
            .Distinct()
            .ToList();

        if (colIndices.Count == 0) return;

        string selectedHex = HighlightBrushHelper.GetSelectedColorHex(cmb_xlsx_highlight_color);
        bool allSameColor = colIndices.All(c =>
            _highlightedColumns.TryGetValue(c, out string? existing) &&
            string.Equals(existing, selectedHex, StringComparison.OrdinalIgnoreCase));

        foreach (int c in colIndices)
        {
            if (allSameColor) _highlightedColumns.Remove(c);
            else _highlightedColumns[c] = selectedHex;
        }

        SaveHighlightsForActiveSheet();
        RefreshVisibleHighlights();
        StatusChanged?.Invoke(this, allSameColor
            ? $"Removed highlight from {colIndices.Count} column(s)"
            : $"Highlighted {colIndices.Count} column(s) ({PinnedFileHighlightPalette.GetDisplayName(selectedHex)})");
    }

    private void OnClearHighlightsClick(object sender, RoutedEventArgs e)
    {
        _highlightedRows.Clear();
        _highlightedColumns.Clear();
        _highlightedCells.Clear();
        SaveHighlightsForActiveSheet();
        RefreshVisibleHighlights();
        StatusChanged?.Invoke(this, "Cleared highlights for active sheet");
    }

    private void OnFirstRowHeaderChanged(object sender, RoutedEventArgs e) => RenderActiveSheet();

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isResettingSearch || _workbook is null) return;
        _ = ApplyXlsxFilterAsync();
    }

    private void OnSearchOptionChanged(object sender, RoutedEventArgs e)
    {
        if (_isResettingSearch || _workbook is null) return;
        _ = ApplyXlsxFilterAsync();
    }

    private SearchMatchLogic GetXlsxMatchLogic()
    {
        if (cmb_xlsx_match_logic?.SelectedItem is ComboBoxItem item && item.Tag is string tag && tag == "All")
        {
            return SearchMatchLogic.All;
        }

        return SearchMatchLogic.Any;
    }

    private void OnSearchMultiMatchChanged(object sender, RoutedEventArgs e)
    {
        if (cmb_xlsx_match_logic is not null)
        {
            cmb_xlsx_match_logic.Visibility = chk_xlsx_multi_match?.IsChecked == true
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
        if (_isResettingSearch || _workbook is null) return;
        _ = ApplyXlsxFilterAsync();
    }

    private void OnSearchSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isResettingSearch || _workbook is null) return;
        _ = ApplyXlsxFilterAsync();
    }

    private void OnSearchBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            ClearXlsxSearch();
            dg_xlsx_grid.Focus();
            e.Handled = true;
        }
    }

    private void OnClearSearchClick(object sender, RoutedEventArgs e)
    {
        ClearXlsxSearch();
        dg_xlsx_grid.Focus();
    }

    private void ClearXlsxSearch()
    {
        _searchRunner.Cancel();
        _isResettingSearch = true;
        try
        {
            txt_xlsx_search.Text = string.Empty;
            if (chk_xlsx_multi_match is not null) chk_xlsx_multi_match.IsChecked = false;
            if (cmb_xlsx_match_logic is not null)
            {
                cmb_xlsx_match_logic.SelectedIndex = 0;
                cmb_xlsx_match_logic.Visibility = Visibility.Collapsed;
            }
            if (cmb_xlsx_search_filter_mode is not null) cmb_xlsx_search_filter_mode.SelectedIndex = 1;
            if (cmb_xlsx_search_filter_target is not null) cmb_xlsx_search_filter_target.SelectedIndex = 0;
            if (btn_xlsx_search_clear is not null) btn_xlsx_search_clear.Visibility = Visibility.Collapsed;
        }
        finally
        {
            _isResettingSearch = false;
        }
        _ = ApplyXlsxFilterAsync();
        StatusChanged?.Invoke(this, "XLSX search cleared");
    }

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
        if (e.Key == Key.C && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            CopySelectedToClipboard(TabularExportScope.SelectedCells);
            e.Handled = true;
        }
        else if (e.Key == Key.H && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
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

    private void OnCopySelectedClick(object sender, RoutedEventArgs e) => CopySelectedToClipboard(TabularExportScope.SelectedCells);

    private void OnCopySelectedRowsClick(object sender, RoutedEventArgs e) => CopySelectedToClipboard(TabularExportScope.SelectedRows);

    private void OnCopySelectedColumnsClick(object sender, RoutedEventArgs e) => CopySelectedToClipboard(TabularExportScope.SelectedColumns);

    private void OnSaveSelectedCellsClick(object sender, RoutedEventArgs e) => SaveSelectedToFile(TabularExportScope.SelectedCells);

    private void OnSaveSelectedRowsClick(object sender, RoutedEventArgs e) => SaveSelectedToFile(TabularExportScope.SelectedRows);

    private void OnSaveSelectedColumnsClick(object sender, RoutedEventArgs e) => SaveSelectedToFile(TabularExportScope.SelectedColumns);

    private void OnExportSelectedMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.ContextMenu is not null)
        {
            btn.ContextMenu.PlacementTarget = btn;
            btn.ContextMenu.Placement = PlacementMode.Bottom;
            btn.ContextMenu.IsOpen = true;
        }
    }

    private TabularExportResult? BuildSelectedExport(TabularExportScope scope)
    {
        XlsxSheetData? sheet = GetActiveSheet();
        if (_workbook is null || sheet is null) return null;

        if (dg_xlsx_grid.SelectedCells.Count == 0)
        {
            StatusChanged?.Invoke(this, "No cells, rows, or columns selected");
            return null;
        }

        var selectedCells = new HashSet<(int RowIndex, int ColumnIndex)>();
        var selectedRows = new List<int>();
        var selectedCols = new List<int>();

        foreach (var cell in dg_xlsx_grid.SelectedCells)
        {
            if (cell.Item is XlsxRowProxy proxy && cell.Column is not null)
            {
                int colIdx = cell.Column.DisplayIndex;
                selectedCells.Add((proxy.RowIndex, colIdx));
                selectedRows.Add(proxy.RowIndex);
                selectedCols.Add(colIdx);
            }
        }

        if (selectedCells.Count == 0)
        {
            StatusChanged?.Invoke(this, "No cells, rows, or columns selected");
            return null;
        }

        IReadOnlyList<int> visibleRows = dg_xlsx_grid.Items
            .OfType<XlsxRowProxy>()
            .Select(p => p.RowIndex)
            .ToArray();

        IReadOnlyList<int> visibleCols = dg_xlsx_grid.Columns
            .Where(c => c.Visibility == Visibility.Visible)
            .Select(c => c.DisplayIndex)
            .OrderBy(i => i)
            .ToArray();

        var selection = new TabularExportSelection(
            scope,
            selectedRows,
            selectedCols,
            visibleRows,
            visibleCols,
            selectedCells);

        bool includeHeaders = chk_xlsx_include_headers.IsChecked == true;
        return TabularExportService.BuildExport(
            _activeHeaders,
            rowIdx => rowIdx >= 0 && rowIdx < sheet.Rows.Count ? sheet.Rows[rowIdx] : [],
            selection,
            includeHeaders);
    }

    private void CopySelectedToClipboard(TabularExportScope scope)
    {
        if (_clipboard is null) return;

        TabularExportResult? export = BuildSelectedExport(scope);
        if (export is null || export.Rows.Count == 0) return;

        string tsv = TabularExportService.FormatDelimited(export.Rows, '\t');
        _clipboard.SetText(tsv);
        StatusChanged?.Invoke(
            this,
            $"Copied {TabularExportService.GetScopeLabel(scope)}: {export.DataRowCount:N0} row(s) × {export.ColumnCount} col(s) as TSV");
    }

    private void SaveSelectedToFile(TabularExportScope scope)
    {
        XlsxSheetData? sheet = GetActiveSheet();
        if (_workbook is null || sheet is null) return;

        TabularExportResult? export = BuildSelectedExport(scope);
        if (export is null || export.Rows.Count == 0) return;

        if (TabularExportDialogHelper.PromptSaveAndWrite(
                _workbook.FilePath,
                sheet.Name,
                TabularExportFormat.Xlsx,
                csvDelimiter: ',',
                export.Rows,
                scope,
                out string? savedPath,
                out string? errorMessage))
        {
            StatusChanged?.Invoke(
                this,
                $"Saved {TabularExportService.GetScopeLabel(scope)} ({export.DataRowCount:N0} row(s) × {export.ColumnCount} col(s)) to {System.IO.Path.GetFileName(savedPath)}");
        }
        else if (!string.IsNullOrEmpty(errorMessage))
        {
            StatusChanged?.Invoke(this, $"Save failed: {errorMessage}");
        }
    }

    private void OnCopyRowClick(object sender, RoutedEventArgs e) => CopySelectedToClipboard(TabularExportScope.SelectedRows);

    private static string Truncate(string text, int maxLength)
        => text.Length <= maxLength ? text : text[..maxLength] + "…";
}
