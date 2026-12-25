namespace TinyFileViewer.Domain;

/// <summary>
/// Per-filename configuration for highlighted Attention Lines and their optional source file.
/// Keyed by file name (case-insensitive) so files with the same name share attention rules.
/// </summary>
public sealed class TextAttentionConfig
{
    public List<int> AttentionLines { get; set; } = [];
    public string? SourceFilePath { get; set; }
}

public enum AttentionLineComparisonStatus
{
    None = 0,
    NoSource = 1,
    IsSource = 2,
    Match = 3,
    Different = 4,
    MissingInSource = 5,
    MissingInTarget = 6
}

public enum AttentionLineApplyMode
{
    /// <summary>
    /// Overwrites target line content at each attention line's 1-based source line index.
    /// </summary>
    Paste = 0,

    /// <summary>
    /// Inserts source line content at each attention line's 1-based source line index (shifting existing lines down).
    /// </summary>
    Insert = 1
}

public sealed record AttentionLineCompareSummary(
    int TotalAttentionLines,
    int MatchedCount,
    int DifferentCount,
    int MissingInSourceCount,
    int MissingInTargetCount,
    bool IsCurrentFileSource,
    string? SourceFilePath,
    IReadOnlyDictionary<int, AttentionLineComparisonStatus> LineStatuses);

public sealed record AttentionLineApplyResult(
    string UpdatedText,
    int AppliedCount,
    int PaddedBlankLines,
    IReadOnlyList<int> AffectedLineNumbers);
