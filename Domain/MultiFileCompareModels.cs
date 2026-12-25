namespace TinyFileViewer.Domain;

/// <summary>
/// Grouping strategy used by the tab context menu's "Compare All" actions.
/// </summary>
public enum CompareGroupMode
{
    All = 0,
    SameType = 1,
    SameName = 2
}

/// <summary>
/// A single cell in an N-file aligned text diff row.
/// </summary>
public sealed record MultiDiffCell(
    int? LineNumber,
    string? Text,
    DiffLineKind Kind);

/// <summary>
/// One aligned row across N compared text files.
/// </summary>
public sealed record MultiDiffRow(
    int? BaselineLineNumber,
    string? BaselineText,
    IReadOnlyList<MultiDiffCell> Cells,
    bool HasAnyDiff,
    int HunkIndex);

/// <summary>
/// Per-file diff counts relative to the selected baseline file.
/// </summary>
public sealed record MultiFileDiffSummary(
    string FilePath,
    int AddedCount,
    int RemovedCount,
    int ModifiedCount,
    int UnchangedCount,
    bool IsBaseline,
    bool AreIdentical);

/// <summary>
/// Complete result of aligning and comparing N text files against a baseline.
/// </summary>
public sealed record MultiTextDiffResult(
    string BaselinePath,
    IReadOnlyList<string> FilePaths,
    IReadOnlyList<MultiDiffRow> Rows,
    IReadOnlyList<MultiFileDiffSummary> Summaries,
    IReadOnlyList<int> HunkFirstRowIndices)
{
    public bool AllIdentical => Summaries.All(s => s.AreIdentical);
}

/// <summary>
/// Metadata and byte-hash comparison entry for one file in an N-file binary/mixed comparison.
/// </summary>
public sealed record MultiBinaryEntry(
    string FilePath,
    FileKind Kind,
    long SizeBytes,
    DateTime ModifiedUtc,
    string Sha256,
    bool IsBaseline,
    bool AreBytesIdenticalToBaseline);
