using System.IO;
using System.Text;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Scope of tabular data to extract from a CSV or XLSX selection.
/// </summary>
public enum TabularExportScope
{
    /// <summary>Only the selected cell rectangle (preserving empty slots for unselected cells).</summary>
    SelectedCells,

    /// <summary>All visible columns for every row that contains at least one selected cell.</summary>
    SelectedRows,

    /// <summary>All visible rows for every column that contains at least one selected cell.</summary>
    SelectedColumns
}

/// <summary>
/// Supported output serialization formats for tabular export.
/// </summary>
public enum TabularExportFormat
{
    Csv,
    Tsv,
    Xlsx
}

/// <summary>
/// Describes the current selection and visible universe for a tabular export operation.
/// </summary>
public sealed record TabularExportSelection(
    TabularExportScope Scope,
    IReadOnlyList<int> SelectedRowIndices,
    IReadOnlyList<int> SelectedColumnIndices,
    IReadOnlyList<int> AllVisibleRowIndices,
    IReadOnlyList<int> AllVisibleColumnIndices,
    IReadOnlySet<(int RowIndex, int ColumnIndex)>? SelectedCells = null);

/// <summary>
/// Result of slicing tabular rows and columns for export or clipboard copy.
/// </summary>
public sealed record TabularExportResult(
    IReadOnlyList<IReadOnlyList<string>> Rows,
    int DataRowCount,
    int ColumnCount);

/// <summary>
/// Pure-C# selection slicing and RFC 4180 / TSV formatting service shared by CSV and XLSX viewers.
/// </summary>
public static class TabularExportService
{
    public static (IReadOnlyList<int> RowIndices, IReadOnlyList<int> ColumnIndices) ResolveTargetIndices(
        TabularExportSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);

        IReadOnlyList<int> selectedRows = selection.SelectedRowIndices
            .Distinct()
            .OrderBy(i => i)
            .ToArray();
        IReadOnlyList<int> selectedCols = selection.SelectedColumnIndices
            .Distinct()
            .OrderBy(i => i)
            .ToArray();

        return selection.Scope switch
        {
            TabularExportScope.SelectedRows => (selectedRows, selection.AllVisibleColumnIndices),
            TabularExportScope.SelectedColumns => (selection.AllVisibleRowIndices, selectedCols),
            _ => (selectedRows, selectedCols)
        };
    }

    public static TabularExportResult BuildExport(
        IReadOnlyList<string> headers,
        Func<int, IReadOnlyList<string>> getRow,
        TabularExportSelection selection,
        bool includeHeaders)
    {
        ArgumentNullException.ThrowIfNull(headers);
        ArgumentNullException.ThrowIfNull(getRow);
        ArgumentNullException.ThrowIfNull(selection);

        var (rowIndices, colIndices) = ResolveTargetIndices(selection);
        if (rowIndices.Count == 0 || colIndices.Count == 0)
        {
            return new TabularExportResult([], 0, 0);
        }

        var outputRows = new List<IReadOnlyList<string>>(rowIndices.Count + (includeHeaders ? 1 : 0));

        if (includeHeaders)
        {
            var headerRow = new string[colIndices.Count];
            for (int c = 0; c < colIndices.Count; c++)
            {
                int colIdx = colIndices[c];
                headerRow[c] = colIdx >= 0 && colIdx < headers.Count ? headers[colIdx] : string.Empty;
            }
            outputRows.Add(headerRow);
        }

        bool useSparseMask = selection.Scope == TabularExportScope.SelectedCells && selection.SelectedCells is not null;

        foreach (int rowIdx in rowIndices)
        {
            IReadOnlyList<string> fullRow = getRow(rowIdx);
            var sliced = new string[colIndices.Count];
            for (int c = 0; c < colIndices.Count; c++)
            {
                int colIdx = colIndices[c];
                bool includeCell = !useSparseMask || selection.SelectedCells!.Contains((rowIdx, colIdx));
                sliced[c] = includeCell && colIdx >= 0 && colIdx < fullRow.Count
                    ? fullRow[colIdx]
                    : string.Empty;
            }
            outputRows.Add(sliced);
        }

        return new TabularExportResult(outputRows, rowIndices.Count, colIndices.Count);
    }

    public static string FormatDelimited(IEnumerable<IReadOnlyList<string>> rows, char delimiter)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var sb = new StringBuilder();
        bool firstRow = true;

        foreach (var row in rows)
        {
            if (!firstRow)
            {
                sb.AppendLine();
            }
            firstRow = false;

            for (int i = 0; i < row.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(delimiter);
                }
                sb.Append(EscapeDelimitedField(row[i], delimiter));
            }
        }

        return sb.ToString();
    }

    public static TabularExportFormat ResolveFormatFromPath(string filePath, TabularExportFormat fallback)
    {
        string ext = Path.GetExtension(filePath);
        if (string.Equals(ext, ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return TabularExportFormat.Xlsx;
        }
        if (string.Equals(ext, ".tsv", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(ext, ".txt", StringComparison.OrdinalIgnoreCase))
        {
            return TabularExportFormat.Tsv;
        }
        if (string.Equals(ext, ".csv", StringComparison.OrdinalIgnoreCase))
        {
            return TabularExportFormat.Csv;
        }
        return fallback;
    }

    public static string GetScopeLabel(TabularExportScope scope) => scope switch
    {
        TabularExportScope.SelectedRows => "row(s)",
        TabularExportScope.SelectedColumns => "column(s)",
        _ => "selection"
    };

    public static string GetDefaultSuffix(TabularExportScope scope) => scope switch
    {
        TabularExportScope.SelectedRows => "rows",
        TabularExportScope.SelectedColumns => "columns",
        _ => "selection"
    };

    private static string EscapeDelimitedField(string? value, char delimiter)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        bool needsQuotes = value.Contains(delimiter) || value.Contains('"') || value.Contains('\n') || value.Contains('\r');
        if (!needsQuotes)
        {
            return value;
        }

        return $"\"{value.Replace("\"", "\"\"")}\"";
    }
}
