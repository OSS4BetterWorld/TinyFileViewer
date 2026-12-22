namespace TinyFileViewer.Domain;

/// <summary>
/// Dominant line ending style detected in a text document.
/// </summary>
public enum LineEndingStyle
{
    CrLf = 0,
    Lf = 1,
    Cr = 2
}

/// <summary>
/// Full in-memory snapshot of a text document loaded for editing, preserving encoding and line-ending metadata.
/// </summary>
public sealed record TextDocumentContent(
    string FilePath,
    string Text,
    string EncodingWebName,
    bool HasBom,
    LineEndingStyle LineEnding,
    long OriginalSizeBytes);

/// <summary>
/// Result of a bulk find-and-replace operation.
/// </summary>
public sealed record TextReplaceResult(
    string UpdatedText,
    int ReplacementCount);
