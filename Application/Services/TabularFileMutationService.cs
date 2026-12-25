using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Pure-C# helper for non-destructive column/sheet deletion mutations on CSV and XLSX data.
/// </summary>
public static class TabularFileMutationService
{
    public static List<IReadOnlyList<string>> BuildRowsWithoutColumns(
        IReadOnlyList<string> headers,
        int dataRowCount,
        Func<int, IReadOnlyList<string>> getRow,
        IReadOnlySet<int> columnsToDelete,
        bool includeHeaders = true)
    {
        ArgumentNullException.ThrowIfNull(headers);
        ArgumentNullException.ThrowIfNull(getRow);
        ArgumentNullException.ThrowIfNull(columnsToDelete);

        var keepIndices = new List<int>(headers.Count);
        for (int c = 0; c < headers.Count; c++)
        {
            if (!columnsToDelete.Contains(c))
            {
                keepIndices.Add(c);
            }
        }

        if (keepIndices.Count == 0)
        {
            throw new InvalidOperationException("Cannot delete all columns. At least one column must remain.");
        }

        var result = new List<IReadOnlyList<string>>(dataRowCount + (includeHeaders ? 1 : 0));
        if (includeHeaders)
        {
            var headerRow = new string[keepIndices.Count];
            for (int i = 0; i < keepIndices.Count; i++)
            {
                headerRow[i] = headers[keepIndices[i]];
            }
            result.Add(headerRow);
        }

        for (int r = 0; r < dataRowCount; r++)
        {
            IReadOnlyList<string> sourceRow = getRow(r);
            var nextRow = new string[keepIndices.Count];
            for (int i = 0; i < keepIndices.Count; i++)
            {
                int srcCol = keepIndices[i];
                nextRow[i] = srcCol < sourceRow.Count ? sourceRow[srcCol] : string.Empty;
            }
            result.Add(nextRow);
        }

        return result;
    }

    public static XlsxSheetData RemoveColumnsFromSheet(
        XlsxSheetData sheet,
        IReadOnlySet<int> columnsToDelete)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(columnsToDelete);

        var keepIndices = new List<int>(sheet.ColumnCount);
        for (int c = 0; c < sheet.ColumnCount; c++)
        {
            if (!columnsToDelete.Contains(c))
            {
                keepIndices.Add(c);
            }
        }

        if (keepIndices.Count == 0)
        {
            throw new InvalidOperationException("Cannot delete all columns. At least one column must remain.");
        }

        var newRows = new List<string[]>(sheet.Rows.Count);
        foreach (string[] row in sheet.Rows)
        {
            var nextRow = new string[keepIndices.Count];
            for (int i = 0; i < keepIndices.Count; i++)
            {
                int srcCol = keepIndices[i];
                nextRow[i] = srcCol < row.Length ? row[srcCol] : string.Empty;
            }
            newRows.Add(nextRow);
        }

        return new XlsxSheetData(sheet.Name, newRows, keepIndices.Count);
    }

    public static IReadOnlyList<XlsxSheetData> RemoveSheet(
        IReadOnlyList<XlsxSheetData> sheets,
        string sheetName)
    {
        ArgumentNullException.ThrowIfNull(sheets);

        if (sheets.Count <= 1)
        {
            throw new InvalidOperationException("Cannot delete the last remaining sheet in the workbook.");
        }

        var remaining = sheets
            .Where(s => !string.Equals(s.Name, sheetName, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (remaining.Count == 0)
        {
            throw new InvalidOperationException("Cannot delete the last remaining sheet in the workbook.");
        }

        return remaining;
    }
}
