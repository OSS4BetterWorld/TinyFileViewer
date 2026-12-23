using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Controls;

public partial class SqliteViewerControl : UserControl, IDocumentViewerControl
{
    private sealed record SqliteObjectItem(SqliteTableSchema Schema)
    {
        public string Name => Schema.Name;
        public string KindBadge => string.Equals(Schema.ObjectType, "view", StringComparison.OrdinalIgnoreCase) ? "VIEW" : "TBL";
        public string RowCountLabel => Schema.RowCount >= 0 ? $"({Schema.RowCount:N0})" : "(?)";
    }

    private sealed record SqliteColumnItem(SqliteColumnInfo Column)
    {
        public string Name => Column.IsPrimaryKey ? $"🔑 {Column.Name}" : Column.Name;
        public string TypeBadge
        {
            get
            {
                string t = string.IsNullOrWhiteSpace(Column.Type) ? "ANY" : Column.Type;
                return Column.NotNull ? $"{t} NN" : t;
            }
        }
        public string DetailTooltip =>
            $"{Column.Name} ({(string.IsNullOrWhiteSpace(Column.Type) ? "ANY" : Column.Type)})" +
            (Column.IsPrimaryKey ? " [PRIMARY KEY]" : "") +
            (Column.NotNull ? " [NOT NULL]" : "") +
            (Column.DefaultValue is not null ? $" DEFAULT {Column.DefaultValue}" : "");
    }

    private sealed record SqliteRowProxy(int RowIndex, string[] Values);

    private ISqliteDatabaseReader? _reader;
    private IClipboardService? _clipboard;
    private SqliteDatabaseSummary? _summary;
    private SqliteTableSchema? _selectedObject;
    private int _currentPage;
    private int _pageSize = 500;
    private long _totalMatchedRows;
    private bool _isCustomQueryMode;
    private bool _isInitializing;
    private double _zoom = 1.0;

    public bool ClickToCopyEnabled { get; set; }

    public event EventHandler<string>? StatusChanged;

    public SqliteViewerControl()
    {
        InitializeComponent();
    }

    public async Task LoadDatabaseAsync(string filePath, ISqliteDatabaseReader reader, IClipboardService clipboard)
    {
        _isInitializing = true;
        _reader = reader;
        _clipboard = clipboard;
        _currentPage = 0;
        _isCustomQueryMode = false;

        _summary = await reader.ReadSummaryAsync(filePath);

        var items = _summary.Tables.Concat(_summary.Views)
            .Select(s => new SqliteObjectItem(s))
            .ToList();

        lst_sqlite_objects.ItemsSource = items;
        lbl_sqlite_info.Text = $"{_summary.Tables.Count} tables, {_summary.Views.Count} views • {FormatSize(_summary.FileSizeBytes)}";

        _isInitializing = false;

        if (items.Count > 0)
        {
            lst_sqlite_objects.SelectedIndex = 0;
        }
        else
        {
            dg_sqlite_grid.Columns.Clear();
            dg_sqlite_grid.ItemsSource = null;
            lst_sqlite_schema.ItemsSource = null;
            StatusChanged?.Invoke(this, $"Opened empty SQLite database: {Path.GetFileName(filePath)}");
        }
    }

    public void RefreshTheme()
    {
        // DynamicResource bindings update automatically on theme switch.
    }

    private async void OnObjectSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (lst_sqlite_objects.SelectedItem is not SqliteObjectItem item) return;

        _selectedObject = item.Schema;
        _currentPage = 0;
        _isCustomQueryMode = false;

        lst_sqlite_schema.ItemsSource = _selectedObject.Columns.Select(c => new SqliteColumnItem(c)).ToList();
        lbl_sqlite_schema_header.Text = $"COLUMNS ({_selectedObject.Columns.Count})";

        string quoted = $"\"{_selectedObject.Name.Replace("\"", "\"\"")}\"";
        txt_sqlite_sql.Text = $"SELECT * FROM {quoted} LIMIT 100;";

        await LoadActiveTablePageAsync();
    }

    private async Task LoadActiveTablePageAsync()
    {
        if (_reader is null || _summary is null || _selectedObject is null) return;

        try
        {
            int offset = _currentPage * _pageSize;
            string? filter = string.IsNullOrWhiteSpace(txt_sqlite_filter.Text) ? null : txt_sqlite_filter.Text;
            var result = await _reader.ReadTableRowsAsync(_summary.FilePath, _selectedObject.Name, offset, _pageSize, filter);

            _totalMatchedRows = result.TotalRowsMatched;
            BindQueryResult(result, offset);
            UpdatePaginationControls();

            StatusChanged?.Invoke(
                this,
                $"{_selectedObject.Name}: showing {result.Rows.Count:N0} of {_totalMatchedRows:N0} rows ({result.ElapsedMs} ms)");
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke(this, $"SQLite error: {ex.Message}");
        }
    }

    private void BindQueryResult(SqliteQueryResult result, int rowOffset)
    {
        dg_sqlite_grid.Columns.Clear();

        for (int c = 0; c < result.ColumnNames.Count; c++)
        {
            int colIdx = c;
            string header = result.ColumnNames[c];
            var col = new DataGridTextColumn
            {
                Header = header,
                Binding = new Binding($"Values[{colIdx}]") { Mode = BindingMode.OneWay },
                Width = DataGridLength.Auto
            };
            dg_sqlite_grid.Columns.Add(col);
        }

        var proxies = new List<SqliteRowProxy>(result.Rows.Count);
        for (int i = 0; i < result.Rows.Count; i++)
        {
            proxies.Add(new SqliteRowProxy(rowOffset + i, result.Rows[i]));
        }

        dg_sqlite_grid.ItemsSource = proxies;
    }

    private void UpdatePaginationControls()
    {
        if (_isCustomQueryMode)
        {
            lbl_sqlite_page.Text = "Query";
            btn_sqlite_prev.IsEnabled = false;
            btn_sqlite_next.IsEnabled = false;
            return;
        }

        int totalPages = Math.Max(1, (int)Math.Ceiling(_totalMatchedRows / (double)_pageSize));
        lbl_sqlite_page.Text = $"Page {_currentPage + 1} / {totalPages}";
        btn_sqlite_prev.IsEnabled = _currentPage > 0;
        btn_sqlite_next.IsEnabled = (_currentPage + 1) < totalPages;
    }

    private async void OnFilterTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isInitializing || _isCustomQueryMode) return;
        _currentPage = 0;
        await LoadActiveTablePageAsync();
    }

    private async void OnPrevPageClick(object sender, RoutedEventArgs e)
    {
        if (_currentPage <= 0 || _isCustomQueryMode) return;
        _currentPage--;
        await LoadActiveTablePageAsync();
    }

    private async void OnNextPageClick(object sender, RoutedEventArgs e)
    {
        if (_isCustomQueryMode) return;
        int totalPages = Math.Max(1, (int)Math.Ceiling(_totalMatchedRows / (double)_pageSize));
        if (_currentPage + 1 >= totalPages) return;
        _currentPage++;
        await LoadActiveTablePageAsync();
    }

    private async void OnPageSizeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (cmb_sqlite_page_size.SelectedItem is ComboBoxItem item &&
            int.TryParse(item.Content?.ToString(), out int size) &&
            size > 0)
        {
            _pageSize = size;
            _currentPage = 0;
            if (!_isCustomQueryMode)
            {
                await LoadActiveTablePageAsync();
            }
        }
    }

    private void OnToggleSqlClick(object sender, RoutedEventArgs e)
    {
        pnl_sqlite_sql.Visibility = btn_sqlite_sql_toggle.IsChecked == true
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private async void OnRunSqlClick(object sender, RoutedEventArgs e)
    {
        await RunCustomSqlAsync();
    }

    private async void OnSqlBoxPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F5 || (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) != 0))
        {
            e.Handled = true;
            await RunCustomSqlAsync();
        }
    }

    private async Task RunCustomSqlAsync()
    {
        if (_reader is null || _summary is null) return;
        string sql = txt_sqlite_sql.Text.Trim();
        if (string.IsNullOrWhiteSpace(sql))
        {
            lbl_sqlite_sql_status.Text = "Enter a SQL query.";
            return;
        }

        try
        {
            _isCustomQueryMode = true;
            var result = await _reader.ExecuteReadOnlyQueryAsync(_summary.FilePath, sql, limit: 1000);
            BindQueryResult(result, 0);
            UpdatePaginationControls();

            string truncNote = result.IsTruncated ? " (truncated at 1,000 rows)" : string.Empty;
            string msg = $"{result.Rows.Count:N0} rows in {result.ElapsedMs} ms{truncNote}";
            lbl_sqlite_sql_status.Text = msg;
            StatusChanged?.Invoke(this, $"SQL query: {msg}");
        }
        catch (Exception ex)
        {
            lbl_sqlite_sql_status.Text = $"Error: {ex.Message}";
            StatusChanged?.Invoke(this, $"SQL error: {ex.Message}");
        }
    }

    private async void OnResetToTableClick(object sender, RoutedEventArgs e)
    {
        _isCustomQueryMode = false;
        _currentPage = 0;
        lbl_sqlite_sql_status.Text = string.Empty;
        await LoadActiveTablePageAsync();
    }

    private void OnLoadingRow(object? sender, DataGridRowEventArgs e)
    {
        if (e.Row.Item is SqliteRowProxy proxy)
        {
            e.Row.Header = (proxy.RowIndex + 1).ToString();
        }
    }

    private void OnGridSelectedCellsChanged(object sender, SelectedCellsChangedEventArgs e)
    {
        if (!ClickToCopyEnabled || _clipboard is null) return;
        if (dg_sqlite_grid.SelectedCells.Count == 1)
        {
            string? val = GetCellText(dg_sqlite_grid.SelectedCells[0]);
            if (val is not null)
            {
                _clipboard.SetText(val);
                StatusChanged?.Invoke(this, "Copied cell to clipboard");
            }
        }
    }

    private void OnCopyCellClick(object sender, RoutedEventArgs e)
    {
        if (_clipboard is null || dg_sqlite_grid.SelectedCells.Count == 0) return;
        string? val = GetCellText(dg_sqlite_grid.SelectedCells[0]);
        if (val is not null)
        {
            _clipboard.SetText(val);
            StatusChanged?.Invoke(this, "Copied cell");
        }
    }

    private void OnCopyRowClick(object sender, RoutedEventArgs e)
    {
        if (_clipboard is null || dg_sqlite_grid.SelectedCells.Count == 0) return;
        if (dg_sqlite_grid.SelectedCells[0].Item is SqliteRowProxy proxy)
        {
            _clipboard.SetText(string.Join('\t', proxy.Values));
            StatusChanged?.Invoke(this, $"Copied row {proxy.RowIndex + 1}");
        }
    }

    private void OnCopySelectionClick(object sender, RoutedEventArgs e)
    {
        if (_clipboard is null || dg_sqlite_grid.SelectedCells.Count == 0) return;

        var grouped = dg_sqlite_grid.SelectedCells
            .Where(c => c.Item is SqliteRowProxy)
            .GroupBy(c => ((SqliteRowProxy)c.Item).RowIndex)
            .OrderBy(g => g.Key);

        var lines = new List<string>();
        foreach (var rowGroup in grouped)
        {
            var cells = rowGroup
                .OrderBy(c => c.Column.DisplayIndex)
                .Select(c => GetCellText(c) ?? string.Empty);
            lines.Add(string.Join('\t', cells));
        }

        if (lines.Count > 0)
        {
            _clipboard.SetText(string.Join(Environment.NewLine, lines));
            StatusChanged?.Invoke(this, $"Copied {lines.Count} row(s) to clipboard");
        }
    }

    private static string? GetCellText(DataGridCellInfo cellInfo)
    {
        if (cellInfo.Item is not SqliteRowProxy proxy) return null;
        int colIdx = cellInfo.Column.DisplayIndex;
        if (colIdx < 0 || colIdx >= proxy.Values.Length) return null;
        return proxy.Values[colIdx];
    }

    private void OnGridPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
        e.Handled = true;
        SetZoom(_zoom + (e.Delta > 0 ? 0.1 : -0.1));
    }

    private void OnZoomOutClick(object sender, RoutedEventArgs e) => SetZoom(_zoom - 0.1);
    private void OnZoomInClick(object sender, RoutedEventArgs e) => SetZoom(_zoom + 0.1);
    private void OnZoomResetClick(object sender, RoutedEventArgs e) => SetZoom(1.0);

    private void SetZoom(double newZoom)
    {
        _zoom = Math.Clamp(newZoom, 0.5, 2.5);
        dg_sqlite_grid.FontSize = 13.0 * _zoom;
        lbl_sqlite_zoom.Text = $"{(int)Math.Round(_zoom * 100)}%";
    }

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024.0):F2} MB";
        return $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} GB";
    }
}
