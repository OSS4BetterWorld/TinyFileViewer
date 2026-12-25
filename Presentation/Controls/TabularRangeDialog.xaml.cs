using System.Windows;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Controls;

public partial class TabularRangeDialog : Window
{
    public int? StartRow { get; private set; }
    public int? EndRow { get; private set; }
    public int? StartColumn { get; private set; }
    public int? EndColumn { get; private set; }

    public TabularRangeDialog(string targetLabel, int totalRows, int totalCols, TabularViewConfig currentConfig)
    {
        InitializeComponent();
        lbl_range_target.Text = $"Configure display range for {targetLabel} (1-based, inclusive).";
        lbl_row_range_hint.Text = $"Row Range (1 – {totalRows:N0}, blank = all)";
        lbl_col_range_hint.Text = $"Column Range (1 – {totalCols:N0}, blank = all)";

        txt_range_start_row.Text = currentConfig.StartRow?.ToString() ?? string.Empty;
        txt_range_end_row.Text = currentConfig.EndRow?.ToString() ?? string.Empty;
        txt_range_start_col.Text = currentConfig.StartColumn?.ToString() ?? string.Empty;
        txt_range_end_col.Text = currentConfig.EndColumn?.ToString() ?? string.Empty;
    }

    private void OnResetClick(object sender, RoutedEventArgs e)
    {
        txt_range_start_row.Text = string.Empty;
        txt_range_end_row.Text = string.Empty;
        txt_range_start_col.Text = string.Empty;
        txt_range_end_col.Text = string.Empty;
        lbl_range_error.Visibility = Visibility.Collapsed;
    }

    private void OnApplyClick(object sender, RoutedEventArgs e)
    {
        if (!TabularDisplayRangeService.TryParseOptionalRange(
                txt_range_start_row.Text,
                txt_range_end_row.Text,
                txt_range_start_col.Text,
                txt_range_end_col.Text,
                out int? startRow,
                out int? endRow,
                out int? startCol,
                out int? endCol,
                out string? error))
        {
            lbl_range_error.Text = error ?? "Invalid range values.";
            lbl_range_error.Visibility = Visibility.Visible;
            return;
        }

        StartRow = startRow;
        EndRow = endRow;
        StartColumn = startCol;
        EndColumn = endCol;
        DialogResult = true;
    }
}
