using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Pure-C# row and column Include/Exclude filtering engine shared by CSV and XLSX viewers.
/// </summary>
public static class TabularFilterService
{
    /// <summary>
    /// Evaluates a single-term search filter against tabular data.
    /// When <paramref name="mode"/> is <see cref="SearchFilterMode.All"/> or <paramref name="query"/> is empty,
    /// both <see cref="TabularFilterResult.VisibleRowIndices"/> and <see cref="TabularFilterResult.VisibleColumnIndices"/> are <c>null</c>.
    /// </summary>
    public static TabularFilterResult Evaluate(
        IReadOnlyList<string> headers,
        int rowCount,
        int columnCount,
        Func<int, IReadOnlyList<string>> getRow,
        string? query,
        SearchFilterMode mode,
        TabularFilterTarget target,
        StringComparison comparison = StringComparison.OrdinalIgnoreCase)
    {
        if (string.IsNullOrEmpty(query))
        {
            return new TabularFilterResult(null, null, rowCount, columnCount);
        }

        return Evaluate(headers, rowCount, columnCount, getRow, [query], mode, target, SearchMatchLogic.Any, comparison);
    }

    /// <summary>
    /// Evaluates a single- or multi-term search filter against tabular data using OR (<see cref="SearchMatchLogic.Any"/>)
    /// or AND (<see cref="SearchMatchLogic.All"/>) logic.
    /// </summary>
    public static TabularFilterResult Evaluate(
        IReadOnlyList<string> headers,
        int rowCount,
        int columnCount,
        Func<int, IReadOnlyList<string>> getRow,
        IReadOnlyList<string>? queries,
        SearchFilterMode mode,
        TabularFilterTarget target,
        SearchMatchLogic matchLogic = SearchMatchLogic.Any,
        StringComparison comparison = StringComparison.OrdinalIgnoreCase,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(headers);
        ArgumentNullException.ThrowIfNull(getRow);

        cancellationToken.ThrowIfCancellationRequested();

        if (mode == SearchFilterMode.All || queries is null || queries.Count == 0)
        {
            return new TabularFilterResult(null, null, rowCount, columnCount);
        }

        return target switch
        {
            TabularFilterTarget.Rows => FilterRows(rowCount, columnCount, getRow, queries, mode, matchLogic, comparison, cancellationToken),
            TabularFilterTarget.Columns => FilterColumns(headers, rowCount, columnCount, getRow, queries, mode, matchLogic, comparison, cancellationToken),
            _ => new TabularFilterResult(null, null, rowCount, columnCount)
        };
    }

    private static TabularFilterResult FilterRows(
        int rowCount,
        int columnCount,
        Func<int, IReadOnlyList<string>> getRow,
        IReadOnlyList<string> queries,
        SearchFilterMode mode,
        SearchMatchLogic matchLogic,
        StringComparison comparison,
        CancellationToken cancellationToken)
    {
        var visibleRows = new List<int>();
        bool requireAll = matchLogic == SearchMatchLogic.All && queries.Count > 1;
        bool[]? matchedTerms = requireAll ? new bool[queries.Count] : null;

        for (int r = 0; r < rowCount; r++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            IReadOnlyList<string> row = getRow(r);
            bool hasMatch;

            if (!requireAll)
            {
                hasMatch = false;
                for (int c = 0; c < row.Count; c++)
                {
                    if (TextSearchService.MatchesTerms(row[c], queries, SearchMatchLogic.Any, comparison))
                    {
                        hasMatch = true;
                        break;
                    }
                }
            }
            else
            {
                Array.Clear(matchedTerms!);
                int remaining = queries.Count;
                for (int c = 0; c < row.Count && remaining > 0; c++)
                {
                    string cell = row[c];
                    if (string.IsNullOrEmpty(cell)) continue;
                    for (int t = 0; t < queries.Count; t++)
                    {
                        if (!matchedTerms![t] && cell.Contains(queries[t], comparison))
                        {
                            matchedTerms[t] = true;
                            remaining--;
                        }
                    }
                }
                hasMatch = remaining == 0;
            }

            if ((mode == SearchFilterMode.IncludeOnly && hasMatch) ||
                (mode == SearchFilterMode.ExcludeOnly && !hasMatch))
            {
                visibleRows.Add(r);
            }
        }

        return new TabularFilterResult([.. visibleRows], null, rowCount, columnCount);
    }

    private static TabularFilterResult FilterColumns(
        IReadOnlyList<string> headers,
        int rowCount,
        int columnCount,
        Func<int, IReadOnlyList<string>> getRow,
        IReadOnlyList<string> queries,
        SearchFilterMode mode,
        SearchMatchLogic matchLogic,
        StringComparison comparison,
        CancellationToken cancellationToken)
    {
        bool requireAll = matchLogic == SearchMatchLogic.All && queries.Count > 1;
        var matchedColumns = new bool[columnCount];

        if (!requireAll)
        {
            int remaining = columnCount;

            for (int c = 0; c < columnCount; c++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (c < headers.Count && TextSearchService.MatchesTerms(headers[c], queries, SearchMatchLogic.Any, comparison))
                {
                    matchedColumns[c] = true;
                    remaining--;
                }
            }

            for (int r = 0; r < rowCount && remaining > 0; r++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                IReadOnlyList<string> row = getRow(r);
                int limit = Math.Min(columnCount, row.Count);
                for (int c = 0; c < limit; c++)
                {
                    if (matchedColumns[c]) continue;
                    if (TextSearchService.MatchesTerms(row[c], queries, SearchMatchLogic.Any, comparison))
                    {
                        matchedColumns[c] = true;
                        remaining--;
                        if (remaining == 0) break;
                    }
                }
            }
        }
        else
        {
            var termHits = new bool[columnCount, queries.Count];
            var remainingTermsPerCol = new int[columnCount];
            int incompleteCols = columnCount;

            for (int c = 0; c < columnCount; c++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                remainingTermsPerCol[c] = queries.Count;
                if (c >= headers.Count || string.IsNullOrEmpty(headers[c])) continue;
                for (int t = 0; t < queries.Count; t++)
                {
                    if (!termHits[c, t] && headers[c].Contains(queries[t], comparison))
                    {
                        termHits[c, t] = true;
                        remainingTermsPerCol[c]--;
                    }
                }
                if (remainingTermsPerCol[c] == 0)
                {
                    matchedColumns[c] = true;
                    incompleteCols--;
                }
            }

            for (int r = 0; r < rowCount && incompleteCols > 0; r++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                IReadOnlyList<string> row = getRow(r);
                int limit = Math.Min(columnCount, row.Count);
                for (int c = 0; c < limit; c++)
                {
                    if (matchedColumns[c] || string.IsNullOrEmpty(row[c])) continue;
                    for (int t = 0; t < queries.Count; t++)
                    {
                        if (!termHits[c, t] && row[c].Contains(queries[t], comparison))
                        {
                            termHits[c, t] = true;
                            remainingTermsPerCol[c]--;
                        }
                    }
                    if (remainingTermsPerCol[c] == 0)
                    {
                        matchedColumns[c] = true;
                        incompleteCols--;
                    }
                }
            }
        }

        var visibleCols = new List<int>(columnCount);
        for (int c = 0; c < columnCount; c++)
        {
            bool hasMatch = matchedColumns[c];
            if ((mode == SearchFilterMode.IncludeOnly && hasMatch) ||
                (mode == SearchFilterMode.ExcludeOnly && !hasMatch))
            {
                visibleCols.Add(c);
            }
        }

        return new TabularFilterResult(null, [.. visibleCols], rowCount, columnCount);
    }
}
