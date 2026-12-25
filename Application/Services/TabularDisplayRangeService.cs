using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Pure-C# helper for applying per-file row/column display ranges and hidden column toggles
/// on top of optional search filter results in CSV and XLSX viewers.
/// </summary>
public static class TabularDisplayRangeService
{
    public static bool HasRowRange(TabularViewConfig config)
        => config.StartRow is > 0 || config.EndRow is > 0;

    public static bool HasColumnRange(TabularViewConfig config)
        => config.StartColumn is > 0 || config.EndColumn is > 0;

    public static bool IsDefault(TabularViewConfig config)
        => config.HiddenColumns.Count == 0 &&
           config.ExcludedColumns.Count == 0 &&
           config.HiddenSheets.Count == 0 &&
           config.ExcludedSheets.Count == 0 &&
           !HasRowRange(config) &&
           !HasColumnRange(config);

    public static HashSet<int> FindEmptyColumns(
        int rowCount,
        int columnCount,
        Func<int, IReadOnlyList<string>> getRow)
    {
        ArgumentNullException.ThrowIfNull(getRow);

        var empty = new HashSet<int>();
        if (columnCount <= 0)
        {
            return empty;
        }

        var hasValue = new bool[columnCount];
        int remaining = columnCount;

        for (int r = 0; r < rowCount && remaining > 0; r++)
        {
            IReadOnlyList<string> row = getRow(r);
            int limit = Math.Min(columnCount, row.Count);
            for (int c = 0; c < limit; c++)
            {
                if (!hasValue[c] && !string.IsNullOrWhiteSpace(row[c]))
                {
                    hasValue[c] = true;
                    remaining--;
                    if (remaining == 0) break;
                }
            }
        }

        for (int c = 0; c < columnCount; c++)
        {
            if (!hasValue[c])
            {
                empty.Add(c);
            }
        }

        return empty;
    }

    public static bool IsSheetVisible(string sheetName, TabularViewConfig workbookConfig)
    {
        if (workbookConfig.ExcludedSheets.Any(s => string.Equals(s, sheetName, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (workbookConfig.HiddenSheets.Any(s => string.Equals(s, sheetName, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Resolves effective 0-based inclusive row indices by combining an optional search filter
    /// with the configured 1-based inclusive display range. Returns <c>null</c> when all rows are visible.
    /// </summary>
    public static int[]? ApplyRowRange(int[]? filteredRows, int totalRows, TabularViewConfig config)
    {
        if (totalRows <= 0)
        {
            return filteredRows;
        }

        if (!HasRowRange(config))
        {
            return filteredRows;
        }

        int startZero = config.StartRow is > 0 ? Math.Clamp(config.StartRow.Value - 1, 0, totalRows) : 0;
        int endZero = config.EndRow is > 0 ? Math.Clamp(config.EndRow.Value - 1, -1, totalRows - 1) : totalRows - 1;

        if (startZero > endZero)
        {
            return [];
        }

        if (filteredRows is null)
        {
            if (startZero == 0 && endZero == totalRows - 1)
            {
                return null;
            }

            int count = endZero - startZero + 1;
            var range = new int[count];
            for (int i = 0; i < count; i++)
            {
                range[i] = startZero + i;
            }
            return range;
        }

        var intersected = new List<int>(filteredRows.Length);
        foreach (int r in filteredRows)
        {
            if (r >= startZero && r <= endZero)
            {
                intersected.Add(r);
            }
        }
        return [.. intersected];
    }

    public static bool IsColumnInRange(int zeroBasedColIndex, int totalColumns, TabularViewConfig config)
    {
        if (zeroBasedColIndex < 0 || zeroBasedColIndex >= totalColumns)
        {
            return false;
        }

        int oneBased = zeroBasedColIndex + 1;
        if (config.StartColumn is > 0 && oneBased < config.StartColumn.Value)
        {
            return false;
        }
        if (config.EndColumn is > 0 && oneBased > config.EndColumn.Value)
        {
            return false;
        }
        return true;
    }

    public static bool IsColumnVisible(
        int zeroBasedColIndex,
        int totalColumns,
        TabularViewConfig config,
        IReadOnlySet<int>? hiddenColumnSet,
        IReadOnlySet<int>? filterVisibleCols,
        IReadOnlySet<int>? excludedColumnSet = null,
        IReadOnlySet<int>? emptyColumnSet = null)
    {
        if (!IsColumnInRange(zeroBasedColIndex, totalColumns, config))
        {
            return false;
        }

        if (excludedColumnSet is not null && excludedColumnSet.Contains(zeroBasedColIndex))
        {
            return false;
        }

        if (hiddenColumnSet is not null && hiddenColumnSet.Contains(zeroBasedColIndex))
        {
            return false;
        }

        if (config.AutoHideEmptyColumns && emptyColumnSet is not null && emptyColumnSet.Contains(zeroBasedColIndex))
        {
            return false;
        }

        if (filterVisibleCols is not null && !filterVisibleCols.Contains(zeroBasedColIndex))
        {
            return false;
        }

        return true;
    }

    public static string FormatConfigSummary(TabularViewConfig config, int emptyHiddenCount = 0)
    {
        var parts = new List<string>(5);
        if (HasRowRange(config))
        {
            string start = config.StartRow?.ToString() ?? "1";
            string end = config.EndRow?.ToString() ?? "end";
            parts.Add($"Rows {start}–{end}");
        }
        if (HasColumnRange(config))
        {
            string start = config.StartColumn?.ToString() ?? "1";
            string end = config.EndColumn?.ToString() ?? "end";
            parts.Add($"Cols {start}–{end}");
        }
        if (config.ExcludedColumns.Count > 0)
        {
            parts.Add($"{config.ExcludedColumns.Count} excluded");
        }
        if (config.HiddenColumns.Count > 0)
        {
            parts.Add($"{config.HiddenColumns.Count} hidden");
        }
        if (emptyHiddenCount > 0)
        {
            parts.Add($"{emptyHiddenCount} empty hidden");
        }
        return string.Join(" | ", parts);
    }

    public static bool TryParseOptionalRange(
        string? startRowText,
        string? endRowText,
        string? startColText,
        string? endColText,
        out int? startRow,
        out int? endRow,
        out int? startCol,
        out int? endCol,
        out string? error)
    {
        startRow = null;
        endRow = null;
        startCol = null;
        endCol = null;
        error = null;

        if (!TryParsePositiveInt(startRowText, "Start Row", out startRow, out error) ||
            !TryParsePositiveInt(endRowText, "End Row", out endRow, out error) ||
            !TryParsePositiveInt(startColText, "Start Column", out startCol, out error) ||
            !TryParsePositiveInt(endColText, "End Column", out endCol, out error))
        {
            return false;
        }

        if (startRow.HasValue && endRow.HasValue && startRow.Value > endRow.Value)
        {
            error = "Start Row must be less than or equal to End Row.";
            return false;
        }

        if (startCol.HasValue && endCol.HasValue && startCol.Value > endCol.Value)
        {
            error = "Start Column must be less than or equal to End Column.";
            return false;
        }

        return true;
    }

    private static bool TryParsePositiveInt(string? raw, string label, out int? value, out string? error)
    {
        value = null;
        error = null;

        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        if (int.TryParse(raw.Trim(), out int parsed) && parsed >= 1)
        {
            value = parsed;
            return true;
        }

        error = $"{label} must be a positive integer (1 or greater) or blank.";
        return false;
    }
}
