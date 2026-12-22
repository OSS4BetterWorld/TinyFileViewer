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
