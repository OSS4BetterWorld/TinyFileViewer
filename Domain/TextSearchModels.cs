namespace TinyFileViewer.Domain;

/// <summary>
/// Represents a single matched substring span within a line (0-based character offset).
/// </summary>
public readonly record struct TextMatchSpan(int Start, int Length);

/// <summary>
/// Represents a single search match in a text document (1-based line number, 0-based character offset).
/// </summary>
public readonly record struct TextSearchMatch(int LineNumber, int Start, int Length);

/// <summary>
/// Represents a rendered slice of a text line combining syntax token kind and search match state.
/// </summary>
public readonly record struct StyledTextSegment(
    int Start,
    int Length,
    SyntaxTokenKind Kind,
    bool IsMatch,
    bool IsCurrentMatch);

/// <summary>
/// Controls whether search shows all items, only matching items, or only non-matching items.
/// </summary>
public enum SearchFilterMode
{
    All = 0,
    IncludeOnly = 1,
    ExcludeOnly = 2
}

/// <summary>
/// Controls whether multi-term search matches when any term matches (OR) or all terms match (AND).
/// </summary>
public enum SearchMatchLogic
{
    Any = 0,
    All = 1
}

/// <summary>
/// Controls whether tabular search filtering applies to rows or columns.
/// </summary>
public enum TabularFilterTarget
{
    Rows = 0,
    Columns = 1
}

/// <summary>
/// Result of a single-pass text search and optional line filtering operation.
/// </summary>
public sealed record TextSearchResult(
    IReadOnlyList<TextSearchMatch> Matches,
    int[]? FilteredLineNumbers);

/// <summary>
/// Result of evaluating a tabular Include/Exclude filter across rows and columns.
/// </summary>
public sealed record TabularFilterResult(
    int[]? VisibleRowIndices,
    int[]? VisibleColumnIndices,
    int TotalRows,
    int TotalColumns)
{
    public int VisibleRowCount => VisibleRowIndices?.Length ?? TotalRows;
    public int VisibleColumnCount => VisibleColumnIndices?.Length ?? TotalColumns;
    public bool IsRowFiltered => VisibleRowIndices is not null;
    public bool IsColumnFiltered => VisibleColumnIndices is not null;
}
