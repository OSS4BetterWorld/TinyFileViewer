namespace TinyFileViewer.Application.Services;

/// <summary>
/// Represents a distinct cell value and its occurrence count inside a tabular column.
/// </summary>
public sealed record TabularValueCount(string Value, string DisplayLabel, int Count);

/// <summary>
/// Pure-C# service for filtering tabular rows by selected cell values with occurrence counting.
/// </summary>
public static class TabularCellValueFilterService
{
    public const string BlankLabel = "(Blank)";

    public static IReadOnlyList<TabularValueCount> BuildValueCounts(
        int rowCount,
        int columnIndex,
        Func<int, IReadOnlyList<string>> getRow,
        IReadOnlyList<int>? restrictToRowIndices = null,
        bool caseSensitive = false)
    {
        ArgumentNullException.ThrowIfNull(getRow);

        var comparer = caseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
        var counts = new Dictionary<string, int>(comparer);

        if (restrictToRowIndices is not null)
        {
            foreach (int r in restrictToRowIndices)
            {
                if (r < 0 || r >= rowCount) continue;
                AddValue(counts, getRow(r), columnIndex);
            }
        }
        else
        {
            for (int r = 0; r < rowCount; r++)
            {
                AddValue(counts, getRow(r), columnIndex);
            }
        }

        return counts
            .OrderByDescending(kvp => kvp.Value)
            .ThenBy(kvp => kvp.Key, comparer)
            .Select(kvp => new TabularValueCount(
                kvp.Key,
                string.IsNullOrEmpty(kvp.Key) ? BlankLabel : kvp.Key,
                kvp.Value))
            .ToList();
    }

    public static int[] FilterRowsByColumnValues(
        int rowCount,
        int columnIndex,
        Func<int, IReadOnlyList<string>> getRow,
        IReadOnlySet<string> allowedValues,
        int[]? existingFilterRows = null,
        bool caseSensitive = false)
    {
        ArgumentNullException.ThrowIfNull(getRow);
        ArgumentNullException.ThrowIfNull(allowedValues);

        if (allowedValues.Count == 0)
        {
            return [];
        }

        var comparer = caseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
        var normalizedSet = new HashSet<string>(allowedValues, comparer);
        var matched = new List<int>();

        if (existingFilterRows is not null)
        {
            foreach (int r in existingFilterRows)
            {
                if (r < 0 || r >= rowCount) continue;
                string value = GetCellValue(getRow(r), columnIndex);
                if (normalizedSet.Contains(value))
                {
                    matched.Add(r);
                }
            }
        }
        else
        {
            for (int r = 0; r < rowCount; r++)
            {
                string value = GetCellValue(getRow(r), columnIndex);
                if (normalizedSet.Contains(value))
                {
                    matched.Add(r);
                }
            }
        }

        return [.. matched];
    }

    private static void AddValue(Dictionary<string, int> counts, IReadOnlyList<string> row, int columnIndex)
    {
        string value = GetCellValue(row, columnIndex);
        if (counts.TryGetValue(value, out int existing))
        {
            counts[value] = existing + 1;
        }
        else
        {
            counts[value] = 1;
        }
    }

    private static string GetCellValue(IReadOnlyList<string> row, int columnIndex) =>
        columnIndex >= 0 && columnIndex < row.Count ? row[columnIndex] ?? string.Empty : string.Empty;
}
