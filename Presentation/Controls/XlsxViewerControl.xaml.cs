using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Files;

namespace TinyFileViewer.Presentation.Controls;

public partial class XlsxViewerControl : UserControl, IDocumentViewerControl
{
    private XlsxWorkbookData? _workbook;
    private IClipboardService? _clipboard;
    private int _activeSheetIndex;
    private double _zoom = 1.0;

    public bool ClickToCopyEnabled { get; set; }

    public event EventHandler<string>? StatusChanged;

    public XlsxViewerControl()
    {
        InitializeComponent();
    }

    public void LoadWorkbook(XlsxWorkbookData workbook, IClipboardService clipboard)
    {
        _workbook = workbook;
        _clipboard = clipboard;
        _activeSheetIndex = 0;

        RenderSheetTabs();
        RenderActiveSheet();
    }

    public void RefreshTheme()
    {
        RenderSheetTabs();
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
        if (_workbook is null || _workbook.Sheets.Count == 0) return;

        var sheet = _workbook.Sheets[Math.Clamp(_activeSheetIndex, 0, _workbook.Sheets.Count - 1)];
        bool firstRowHeader = chk_xlsx_first_row_header.IsChecked == true;
        string filter = txt_xlsx_search.Text.Trim();

        dg_xlsx_grid.Columns.Clear();

        IReadOnlyList<string[]> dataRows = sheet.Rows;
        string[]? headerRow = null;
        if (firstRowHeader && sheet.Rows.Count > 0)
        {
            headerRow = sheet.Rows[0];
            dataRows = sheet.Rows.Skip(1).ToList();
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
                Binding = new Binding($"[{i}]") { Mode = BindingMode.OneWay },
                Width = new DataGridLength(1, DataGridLengthUnitType.Auto),
                MaxWidth = 360
            };
            dg_xlsx_grid.Columns.Add(col);
        }

        if (!string.IsNullOrEmpty(filter))
        {
            dataRows = dataRows
                .Where(row => row.Any(cell => cell.Contains(filter, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }

        dg_xlsx_grid.ItemsSource = dataRows;
        lbl_xlsx_info.Text = $"Sheet {_activeSheetIndex + 1}/{_workbook.Sheets.Count} | {dataRows.Count:N0} rows × {colCount} cols";
        StatusChanged?.Invoke(this, $"Viewing '{sheet.Name}' ({dataRows.Count:N0} rows × {colCount} cols)");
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

    private void OnGridSelectedCellsChanged(object sender, SelectedCellsChangedEventArgs e)
    {
        if (dg_xlsx_grid.SelectedCells.Count == 0) return;

        var cellInfo = dg_xlsx_grid.SelectedCells[0];
        if (cellInfo.Item is string[] row)
        {
            int colIndex = dg_xlsx_grid.Columns.IndexOf(cellInfo.Column);
            if (colIndex >= 0 && colIndex < row.Length)
            {
                string val = row[colIndex];
                if (ClickToCopyEnabled && _clipboard is not null)
                {
                    _clipboard.SetText(val);
                    StatusChanged?.Invoke(this, $"Copied cell: {Truncate(val, 60)}");
                }
                else
                {
                    StatusChanged?.Invoke(this, $"Cell [{XlsxWorkbookReader.FormatColumnLetters(colIndex)}]: {Truncate(val, 80)}");
                }
            }
        }
    }

    private void OnCopyCellClick(object sender, RoutedEventArgs e)
    {
        if (_clipboard is null || dg_xlsx_grid.SelectedCells.Count == 0) return;

        var cellInfo = dg_xlsx_grid.SelectedCells[0];
        if (cellInfo.Item is string[] row)
        {
            int colIndex = dg_xlsx_grid.Columns.IndexOf(cellInfo.Column);
            if (colIndex >= 0 && colIndex < row.Length)
            {
                _clipboard.SetText(row[colIndex]);
                StatusChanged?.Invoke(this, "Copied cell to clipboard");
            }
        }
    }

    private void OnCopyRowClick(object sender, RoutedEventArgs e)
    {
        if (_clipboard is null || dg_xlsx_grid.SelectedCells.Count == 0) return;

        var cellInfo = dg_xlsx_grid.SelectedCells[0];
        if (cellInfo.Item is string[] row)
        {
            string tsv = string.Join("\t", row);
            _clipboard.SetText(tsv);
            StatusChanged?.Invoke(this, "Copied row to clipboard");
        }
    }

    private static string Truncate(string text, int maxLength)
        => text.Length <= maxLength ? text : text[..maxLength] + "…";
}
