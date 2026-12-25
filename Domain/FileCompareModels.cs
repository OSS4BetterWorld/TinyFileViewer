namespace TinyFileViewer.Domain;

/// <summary>
/// Classification of a single row in a file comparison.
/// </summary>
public enum DiffLineKind
{
    Unchanged = 0,
    Added = 1,
    Removed = 2,
    Modified = 3
}

/// <summary>
/// Options controlling how text lines are normalized during comparison.
/// </summary>
public sealed record FileCompareOptions(
    bool IgnoreWhitespace = false,
    bool IgnoreCase = false,
    int? StartOffset = null,
    int? EndOffset = null);

/// <summary>
/// A single aligned row in a side-by-side or unified diff result.
/// </summary>
public sealed record DiffRow(
    int? LeftLineNumber,
    string? LeftText,
    int? RightLineNumber,
    string? RightText,
    DiffLineKind Kind,
    int HunkIndex);

/// <summary>
/// A contiguous group of changed rows for hunk navigation.
/// </summary>
public sealed record DiffHunk(
    int HunkIndex,
    int FirstRowIndex,
    int RowCount,
    int AddedCount,
    int RemovedCount,
    int ModifiedCount);

/// <summary>
/// Complete result of comparing two text files or line lists.
/// </summary>
public sealed record TextDiffResult(
    IReadOnlyList<DiffRow> Rows,
    IReadOnlyList<DiffHunk> Hunks,
    int AddedCount,
    int RemovedCount,
    int ModifiedCount,
    int UnchangedCount)
{
    public bool AreIdentical => AddedCount == 0 && RemovedCount == 0 && ModifiedCount == 0;
}

/// <summary>
/// Metadata and byte-level hash comparison for non-text or mismatched files.
/// </summary>
public sealed record BinaryCompareMetadata(
    string LeftPath,
    string RightPath,
    long LeftSize,
    long RightSize,
    DateTime LeftModifiedUtc,
    DateTime RightModifiedUtc,
    string LeftSha256,
    string RightSha256,
    bool AreBytesIdentical);
