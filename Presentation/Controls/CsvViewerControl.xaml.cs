using System.IO;
using System.Text;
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
    private readonly Dictionary<int, string> _highlightedColumns = [];
    private readonly Dictionary<CsvCellCoord, string> _highlightedCells = [];
    private TabularViewConfig _viewConfig = new();
    private readonly HashSet<int> _hiddenColumns = [];
    private readonly HashSet<int> _excludedColumns = [];
    private HashSet<int> _emptyColumns = [];
    private int? _cellFilterColumnIndex;
    private HashSet<string>? _cellFilterValues;

    private double _zoom = 1.0;
    private bool _isPanning;
    private Point _panStart;
    private double _panStartH;
    private double _panStartV;
    private ScrollViewer? _gridScrollViewer;
    private bool _isResettingSearch;
    private readonly LatestSearchRunner _searchRunner = new();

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
        _highlightedColumns.Clear();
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

        _hiddenColumns.Clear();
        _excludedColumns.Clear();
        _cellFilterColumnIndex = null;
        _cellFilterValues = null;
        _viewConfig = _appData?.GetCsvViewConfig(csvSource.FilePath) ?? new TabularViewConfig();
        foreach (int colIdx in _viewConfig.HiddenColumns)
        {
            if (colIdx >= 0 && colIdx < csvSource.ColumnCount)
            {
                _hiddenColumns.Add(colIdx);
            }
        }
        foreach (int colIdx in _viewConfig.ExcludedColumns)
        {
            if (colIdx >= 0 && colIdx < csvSource.ColumnCount)
            {
                _excludedColumns.Add(colIdx);
            }
        }
        if (chk_csv_hide_empty_cols is not null)
        {
            chk_csv_hide_empty_cols.IsChecked = _viewConfig.AutoHideEmptyColumns;
        }
        _emptyColumns = TabularDisplayRangeService.FindEmptyColumns(csvSource.DataRowCount, csvSource.ColumnCount, csvSource.GetRow);

        ApplyColumnHeaderHighlights();
        ResetSearchControls();
        _ = ApplyCsvFilterAsync();
        StatusChanged?.Invoke(this, $"Loaded CSV | Total Rows: {csvSource.DataRowCount:N0} | Cols: {csvSource.ColumnCount}");
    }

    private void UpdateCsvInfoBadge(int visibleRows, int visibleCols)
    {
        if (_csvSource is null) return;
        string delimLabel = _csvSource.Delimiter == '\t' ? "TAB" : $"'{_csvSource.Delimiter}'";
        string rowPart = visibleRows == _csvSource.DataRowCount
            ? $"{visibleRows:N0} rows"
            : $"{visibleRows:N0}/{_csvSource.DataRowCount:N0} rows";
        string colPart = visibleCols == _csvSource.ColumnCount
            ? $"{visibleCols} cols"
            : $"{visibleCols}/{_csvSource.ColumnCount} cols";
        int emptyHidden = _viewConfig.AutoHideEmptyColumns
            ? _emptyColumns.Count(c => !_hiddenColumns.Contains(c) && !_excludedColumns.Contains(c))
            : 0;
        string cfgSummary = TabularDisplayRangeService.FormatConfigSummary(_viewConfig, emptyHidden);
        if (_cellFilterColumnIndex.HasValue && _cellFilterValues is not null)
        {
            string cellTag = $"Cell filter ({_cellFilterValues.Count})";
            cfgSummary = string.IsNullOrEmpty(cfgSummary) ? cellTag : $"{cfgSummary} | {cellTag}";
        }
        lbl_csv_info.Text = string.IsNullOrEmpty(cfgSummary)
            ? $"{rowPart} × {colPart} | Delim: {delimLabel}"
            : $"{rowPart} × {colPart} | {cfgSummary} | Delim: {delimLabel}";
        StatusChanged?.Invoke(this, $"Total Rows: {_csvSource.DataRowCount:N0} | Showing: {visibleRows:N0} rows × {visibleCols}/{_csvSource.ColumnCount} cols");
    }

    private void ResetSearchControls()
    {
        _searchRunner.Cancel();
        _isResettingSearch = true;
        try
        {
            if (txt_csv_search is not null) txt_csv_search.Text = string.Empty;
            if (chk_csv_multi_match is not null) chk_csv_multi_match.IsChecked = false;
            if (cmb_csv_match_logic is not null)
            {
                cmb_csv_match_logic.SelectedIndex = 0;
                cmb_csv_match_logic.Visibility = Visibility.Collapsed;
            }
            if (cmb_csv_search_filter_mode is not null) cmb_csv_search_filter_mode.SelectedIndex = 1;
            if (cmb_csv_search_filter_target is not null) cmb_csv_search_filter_target.SelectedIndex = 0;
            if (btn_csv_search_clear is not null) btn_csv_search_clear.Visibility = Visibility.Collapsed;
        }
        finally
        {
            _isResettingSearch = false;
        }
    }

    private SearchFilterMode GetCsvFilterMode()
    {
        if (cmb_csv_search_filter_mode?.SelectedItem is ComboBoxItem item && item.Tag is string tag)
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

    private TabularFilterTarget GetCsvFilterTarget()
    {
        if (cmb_csv_search_filter_target?.SelectedItem is ComboBoxItem item && item.Tag is string tag)
        {
            return tag == "Columns" ? TabularFilterTarget.Columns : TabularFilterTarget.Rows;
        }

        return TabularFilterTarget.Rows;
    }

    private async Task ApplyCsvFilterAsync()
    {
        VirtualizedCsvSource? source = _csvSource;
        if (source is null) return;

        string query = txt_csv_search?.Text ?? string.Empty;
        bool multiMatch = chk_csv_multi_match?.IsChecked == true;
        SearchMatchLogic matchLogic = GetCsvMatchLogic();
        StringComparison comparison = chk_csv_match_case?.IsChecked == true
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;
        IReadOnlyList<string> terms = TextSearchService.ParseSearchTerms(query, multiMatch, comparison);
        bool hasQuery = terms.Count > 0;
        if (btn_csv_search_clear is not null)
        {
            btn_csv_search_clear.Visibility = !string.IsNullOrEmpty(query) ? Visibility.Visible : Visibility.Collapsed;
        }

        SearchFilterMode mode = GetCsvFilterMode();
        TabularFilterTarget target = GetCsvFilterTarget();

        if (!hasQuery || mode == SearchFilterMode.All)
        {
            _searchRunner.Cancel();
            int[]? rangedRows = TabularDisplayRangeService.ApplyRowRange(null, source.DataRowCount, _viewConfig);
            rangedRows = ApplyCellValueFilter(source, rangedRows);
            dg_csv_virtual.ItemsSource = new VirtualizingCsvRowList(source, rangedRows);
            int visibleCols = ApplyColumnVisibility(source.ColumnCount, null);
            int visibleRows = rangedRows?.Length ?? source.DataRowCount;
            UpdateCsvInfoBadge(visibleRows, visibleCols);
            return;
        }

        lbl_csv_info.Text = "Searching…";

        var (completed, result) = await _searchRunner.RunAsync(token =>
            TabularFilterService.Evaluate(
                source.Headers,
                source.DataRowCount,
                source.ColumnCount,
                source.GetRow,
                terms,
                mode,
                target,
                matchLogic,
                comparison,
                cancellationToken: token));

        if (!completed || result is null || !ReferenceEquals(_csvSource, source))
        {
            return;
        }

        int[]? effectiveRows = TabularDisplayRangeService.ApplyRowRange(result.VisibleRowIndices, source.DataRowCount, _viewConfig);
        effectiveRows = ApplyCellValueFilter(source, effectiveRows);
        dg_csv_virtual.ItemsSource = new VirtualizingCsvRowList(source, effectiveRows);

        HashSet<int>? visibleColSet = result.VisibleColumnIndices is not null
            ? [.. result.VisibleColumnIndices]
            : null;
        int visibleColCount = ApplyColumnVisibility(source.ColumnCount, visibleColSet);
        int visibleRowCount = effectiveRows?.Length ?? source.DataRowCount;

        UpdateCsvInfoBadge(visibleRowCount, visibleColCount);

        string modeLabel = mode == SearchFilterMode.IncludeOnly ? "Included" : "Excluded";
        string targetLabel = target == TabularFilterTarget.Columns ? "column(s)" : "row(s)";
        StatusChanged?.Invoke(
            this,
            $"{modeLabel} {targetLabel} matching '{query}' — Total Rows: {result.TotalRows:N0} | Showing: {visibleRowCount:N0}/{result.TotalRows:N0} rows × {visibleColCount}/{result.TotalColumns} cols");
    }

    private int[]? ApplyCellValueFilter(VirtualizedCsvSource source, int[]? currentRows)
    {
        if (!_cellFilterColumnIndex.HasValue || _cellFilterValues is null)
        {
            return currentRows;
        }

        return TabularCellValueFilterService.FilterRowsByColumnValues(
            source.DataRowCount,
            _cellFilterColumnIndex.Value,
            source.GetRow,
            _cellFilterValues,
            currentRows);
    }

    private int ApplyColumnVisibility(int totalColumns, IReadOnlySet<int>? filterVisibleCols)
    {
        int visibleCount = 0;
        for (int i = 0; i < dg_csv_virtual.Columns.Count; i++)
        {
            bool visible = TabularDisplayRangeService.IsColumnVisible(
                i,
                totalColumns,
                _viewConfig,
                _hiddenColumns,
                filterVisibleCols,
                _excludedColumns,
                _emptyColumns);
            dg_csv_virtual.Columns[i].Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (visible) visibleCount++;
        }
        return visibleCount;
    }

    private void SaveViewConfig()
    {
        if (_csvSource is null) return;
        _viewConfig.HiddenColumns = [.. _hiddenColumns.Order()];
        _viewConfig.ExcludedColumns = [.. _excludedColumns.Order()];
        _appData?.SaveCsvViewConfig(_csvSource.FilePath, _viewConfig);
    }

    private void OnAutoHideEmptyColsChanged(object sender, RoutedEventArgs e)
    {
        if (_csvSource is null) return;
        _viewConfig.AutoHideEmptyColumns = chk_csv_hide_empty_cols.IsChecked == true;
        SaveViewConfig();
        _ = ApplyCsvFilterAsync();
    }

    private void OnColumnsMenuClick(object sender, RoutedEventArgs e)
    {
        if (_csvSource is null || sender is not Button btn) return;

        var menu = new ContextMenu();
        var showAll = new MenuItem { Header = "Show All Columns (except excluded)" };
        showAll.Click += (_, _) =>
        {
            _hiddenColumns.Clear();
            SaveViewConfig();
            _ = ApplyCsvFilterAsync();
            StatusChanged?.Invoke(this, "Showing all non-excluded CSV columns");
        };
        menu.Items.Add(showAll);

        var hideAll = new MenuItem { Header = "Hide All Columns" };
        hideAll.Click += (_, _) =>
        {
            _hiddenColumns.Clear();
            for (int i = 0; i < _csvSource.ColumnCount; i++) _hiddenColumns.Add(i);
            SaveViewConfig();
            _ = ApplyCsvFilterAsync();
            StatusChanged?.Invoke(this, "Hid all CSV columns");
        };
        menu.Items.Add(hideAll);
        menu.Items.Add(new Separator());

        for (int i = 0; i < _csvSource.ColumnCount; i++)
        {
            int colIdx = i;
            string header = string.IsNullOrWhiteSpace(_csvSource.Headers[i]) ? $"Col {i + 1}" : _csvSource.Headers[i];
            bool isExcluded = _excludedColumns.Contains(colIdx);
            bool isEmpty = _viewConfig.AutoHideEmptyColumns && _emptyColumns.Contains(colIdx);
            string suffix = isExcluded ? " [Excluded]" : isEmpty ? " [Empty]" : string.Empty;

            var item = new MenuItem
            {
                Header = $"{i + 1}: {header}{suffix}",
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
                    SaveViewConfig();
                    _ = ApplyCsvFilterAsync();
                    StatusChanged?.Invoke(this, $"Restored excluded column '{header}'");
                };
            }
            else
            {
                item.Click += (_, _) =>
                {
                    if (item.IsChecked) _hiddenColumns.Remove(colIdx);
                    else _hiddenColumns.Add(colIdx);
                    SaveViewConfig();
                    _ = ApplyCsvFilterAsync();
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
        if (_csvSource is null || dg_csv_virtual.SelectedCells.Count == 0) return;

        var colIndices = dg_csv_virtual.SelectedCells
            .Where(c => c.Column is not null)
            .Select(c => c.Column.DisplayIndex)
            .Distinct()
            .ToList();

        if (colIndices.Count == 0) return;

        foreach (int colIdx in colIndices)
        {
            _excludedColumns.Add(colIdx);
        }
        SaveViewConfig();
        _ = ApplyCsvFilterAsync();
        StatusChanged?.Invoke(this, $"Excluded {colIndices.Count} column(s) (always hidden for this file)");
    }

    private void OnDeleteSelectedColumnsClick(object sender, RoutedEventArgs e)
    {
        if (_csvSource is null || dg_csv_virtual.SelectedCells.Count == 0) return;

        var colIndices = dg_csv_virtual.SelectedCells
            .Where(c => c.Column is not null)
            .Select(c => c.Column.DisplayIndex)
            .ToHashSet();

        if (colIndices.Count == 0) return;

        if (colIndices.Count >= _csvSource.ColumnCount)
        {
            MessageBox.Show("Cannot delete all columns. At least one column must remain.", "Delete Columns", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string names = string.Join(", ", colIndices.Order().Select(i => i < _csvSource.Headers.Count && !string.IsNullOrWhiteSpace(_csvSource.Headers[i]) ? _csvSource.Headers[i] : $"Col {i + 1}"));
        var (mode, targetPath) = TabularDeleteSaveHelper.PromptDeleteSaveTarget(
            _csvSource.FilePath,
            $"Delete {colIndices.Count} column(s): {names}?",
            "CSV Files (*.csv)|*.csv|TSV Files (*.tsv)|*.tsv|Text Files (*.txt)|*.txt");

        if (mode == TabularSaveMode.Cancel || string.IsNullOrEmpty(targetPath)) return;

        try
        {
            var rows = TabularFileMutationService.BuildRowsWithoutColumns(
                _csvSource.Headers,
                _csvSource.DataRowCount,
                _csvSource.GetRow,
                colIndices,
                includeHeaders: true);

            char delim = string.Equals(Path.GetExtension(targetPath), ".tsv", StringComparison.OrdinalIgnoreCase)
                ? '\t'
                : _csvSource.Delimiter;
            string content = TabularExportService.FormatDelimited(rows, delim);
            File.WriteAllText(targetPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            if (mode == TabularSaveMode.Overwrite)
            {
                StatusChanged?.Invoke(this, $"Deleted {colIndices.Count} column(s) and overwrote {Path.GetFileName(targetPath)}");
                FileSaved?.Invoke(this, targetPath);
            }
            else
            {
                StatusChanged?.Invoke(this, $"Deleted {colIndices.Count} column(s) and saved to {Path.GetFileName(targetPath)}");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            MessageBox.Show($"Failed to save file:\n{ex.Message}", "Delete Columns Error", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusChanged?.Invoke(this, $"Delete failed: {ex.Message}");
        }
    }

    private void OnFilterBySelectedCellsClick(object sender, RoutedEventArgs e)
    {
        if (_csvSource is null || dg_csv_virtual.SelectedCells.Count == 0) return;

        var first = dg_csv_virtual.SelectedCells.FirstOrDefault(c => c.Item is CsvRowProxy && c.Column is not null);
        if (first.Item is not CsvRowProxy || first.Column is null) return;

        int colIdx = first.Column.DisplayIndex;
        var selectedValues = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var cell in dg_csv_virtual.SelectedCells)
        {
            if (cell.Item is CsvRowProxy proxy && cell.Column is not null && cell.Column.DisplayIndex == colIdx)
            {
                selectedValues.Add(proxy[colIdx]);
            }
        }

        _cellFilterColumnIndex = colIdx;
        _cellFilterValues = selectedValues;
        _ = ApplyCsvFilterAsync();
    }

    private void OnFilterByColumnValuesClick(object sender, RoutedEventArgs e)
    {
        if (_csvSource is null || dg_csv_virtual.SelectedCells.Count == 0) return;

        var first = dg_csv_virtual.SelectedCells.FirstOrDefault(c => c.Column is not null);
        if (first.Column is null) return;

        int colIdx = first.Column.DisplayIndex;
        string colName = colIdx < _csvSource.Headers.Count && !string.IsNullOrWhiteSpace(_csvSource.Headers[colIdx])
            ? _csvSource.Headers[colIdx]
            : $"Col {colIdx + 1}";

        IReadOnlyList<TabularValueCount> valueCounts = TabularCellValueFilterService.BuildValueCounts(
            _csvSource.DataRowCount,
            colIdx,
            _csvSource.GetRow);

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
            _ = ApplyCsvFilterAsync();
        }
    }

    private void OnClearCellFilterClick(object sender, RoutedEventArgs e)
    {
        _cellFilterColumnIndex = null;
        _cellFilterValues = null;
        _ = ApplyCsvFilterAsync();
    }

    private void OnHideSelectedColumnsClick(object sender, RoutedEventArgs e)
    {
        if (_csvSource is null || dg_csv_virtual.SelectedCells.Count == 0) return;

        var colIndices = dg_csv_virtual.SelectedCells
            .Where(c => c.Column is not null)
            .Select(c => c.Column.DisplayIndex)
            .Distinct()
            .ToList();

        if (colIndices.Count == 0) return;

        foreach (int colIdx in colIndices)
        {
            _hiddenColumns.Add(colIdx);
        }
        SaveViewConfig();
        _ = ApplyCsvFilterAsync();
        StatusChanged?.Invoke(this, $"Hid {colIndices.Count} column(s)");
    }

    private void OnShowAllColumnsClick(object sender, RoutedEventArgs e)
    {
        if (_csvSource is null) return;
        _hiddenColumns.Clear();
        SaveViewConfig();
        _ = ApplyCsvFilterAsync();
        StatusChanged?.Invoke(this, "Showing all CSV columns");
    }

    private void OnConfigureRangeClick(object sender, RoutedEventArgs e)
    {
        if (_csvSource is null) return;

        string label = System.IO.Path.GetFileName(_csvSource.FilePath);
        var dialog = new TabularRangeDialog(label, _csvSource.DataRowCount, _csvSource.ColumnCount, _viewConfig)
        {
            Owner = Window.GetWindow(this)
        };

        if (dialog.ShowDialog() == true)
        {
            _viewConfig.StartRow = dialog.StartRow;
            _viewConfig.EndRow = dialog.EndRow;
            _viewConfig.StartColumn = dialog.StartColumn;
            _viewConfig.EndColumn = dialog.EndColumn;
            SaveViewConfig();
            _ = ApplyCsvFilterAsync();
            string summary = TabularDisplayRangeService.FormatConfigSummary(_viewConfig);
            StatusChanged?.Invoke(this, string.IsNullOrEmpty(summary) ? "Reset CSV display range to all rows & columns" : $"Applied CSV display range: {summary}");
        }
    }

    private SearchMatchLogic GetCsvMatchLogic()
    {
        if (cmb_csv_match_logic?.SelectedItem is ComboBoxItem item && item.Tag is string tag && tag == "All")
        {
            return SearchMatchLogic.All;
        }

        return SearchMatchLogic.Any;
    }

    private void OnSearchMultiMatchChanged(object sender, RoutedEventArgs e)
    {
        if (cmb_csv_match_logic is not null)
        {
            cmb_csv_match_logic.Visibility = chk_csv_multi_match?.IsChecked == true
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
        if (_isResettingSearch || _csvSource is null) return;
        _ = ApplyCsvFilterAsync();
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isResettingSearch || _csvSource is null) return;
        _ = ApplyCsvFilterAsync();
    }

    private void OnSearchOptionChanged(object sender, RoutedEventArgs e)
    {
        if (_isResettingSearch || _csvSource is null) return;
        _ = ApplyCsvFilterAsync();
    }

    private void OnSearchBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            ClearCsvSearch();
            dg_csv_virtual.Focus();
            e.Handled = true;
        }
    }

    private void OnClearSearchClick(object sender, RoutedEventArgs e)
    {
        ClearCsvSearch();
        dg_csv_virtual.Focus();
    }

    private void ClearCsvSearch()
    {
        ResetSearchControls();
        _ = ApplyCsvFilterAsync();
        StatusChanged?.Invoke(this, "CSV search cleared");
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
        for (int i = 0; i < dg_csv_virtual.Columns.Count; i++)
        {
            var col = dg_csv_virtual.Columns[i];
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

    private void OnToggleHighlightColumnsClick(object sender, RoutedEventArgs e)
    {
        if (_csvSource is null || dg_csv_virtual.SelectedCells.Count == 0) return;

        var colIndices = dg_csv_virtual.SelectedCells
            .Where(c => c.Column is not null)
            .Select(c => c.Column.DisplayIndex)
            .Distinct()
            .ToList();

        if (colIndices.Count == 0) return;

        string selectedHex = HighlightBrushHelper.GetSelectedColorHex(cmb_csv_highlight_color);
        bool allSameColor = colIndices.All(c =>
            _highlightedColumns.TryGetValue(c, out string? existing) &&
            string.Equals(existing, selectedHex, StringComparison.OrdinalIgnoreCase));

        foreach (int c in colIndices)
        {
            if (allSameColor) _highlightedColumns.Remove(c);
            else _highlightedColumns[c] = selectedHex;
        }

        SaveHighlights();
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

    private async void OnCopyFullClick(object sender, RoutedEventArgs e)
    {
        if (_csvSource is null || _clipboard is null) return;
        string full = await _csvSource.GetFullCsvTextAsync();
        _clipboard.SetText(full);
        StatusChanged?.Invoke(this, $"Copied full CSV ({_csvSource.DataRowCount:N0} data rows)");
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
        if (_csvSource is null) return null;

        if (dg_csv_virtual.SelectedCells.Count == 0)
        {
            StatusChanged?.Invoke(this, "No cells, rows, or columns selected");
            return null;
        }

        var selectedCells = new HashSet<(int RowIndex, int ColumnIndex)>();
        var selectedRows = new List<int>();
        var selectedCols = new List<int>();

        foreach (var cell in dg_csv_virtual.SelectedCells)
        {
            if (cell.Item is CsvRowProxy proxy && cell.Column is not null)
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

        IReadOnlyList<int> visibleRows = dg_csv_virtual.ItemsSource is VirtualizingCsvRowList rowList
            ? rowList.GetAllRowIndices()
            : Enumerable.Range(0, _csvSource.DataRowCount).ToArray();

        IReadOnlyList<int> visibleCols = dg_csv_virtual.Columns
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

        bool includeHeaders = chk_csv_include_headers.IsChecked == true;
        return TabularExportService.BuildExport(_csvSource.Headers, _csvSource.GetRow, selection, includeHeaders);
    }

    private void CopySelectedToClipboard(TabularExportScope scope)
    {
        if (_csvSource is null || _parser is null || _clipboard is null) return;

        TabularExportResult? export = BuildSelectedExport(scope);
        if (export is null || export.Rows.Count == 0) return;

        string formatted = _parser.FormatRows(export.Rows, _csvSource.Delimiter);
        _clipboard.SetText(formatted);
        StatusChanged?.Invoke(
            this,
            $"Copied {TabularExportService.GetScopeLabel(scope)}: {export.DataRowCount:N0} row(s) × {export.ColumnCount} col(s) as CSV");
    }

    private void SaveSelectedToFile(TabularExportScope scope)
    {
        if (_csvSource is null) return;

        TabularExportResult? export = BuildSelectedExport(scope);
        if (export is null || export.Rows.Count == 0) return;

        if (TabularExportDialogHelper.PromptSaveAndWrite(
                _csvSource.FilePath,
                sheetName: null,
                TabularExportFormat.Csv,
                _csvSource.Delimiter,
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
