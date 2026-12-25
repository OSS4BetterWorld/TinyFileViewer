namespace TinyFileViewer.Domain;

public enum FoldingStrategy
{
    None = 0,
    Braces = 1,
    Indentation = 2,
    XmlTags = 3
}

/// <summary>
/// Represents a collapsible section in a text file. Both line numbers are 1-based inclusive.
/// When collapsed, <see cref="StartLine"/> remains visible and lines <see cref="StartLine"/>+1 .. <see cref="EndLine"/> are hidden.
/// </summary>
public sealed record FoldableRegion(int StartLine, int EndLine, int IndentLevel = 0)
{
    public int HiddenLineCount => Math.Max(0, EndLine - StartLine);
}
