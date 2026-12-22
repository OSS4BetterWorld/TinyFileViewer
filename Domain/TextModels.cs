namespace TinyFileViewer.Domain;

/// <summary>
/// Represents a single indexed line in a text-based file.
/// </summary>
public sealed record TextLine(int LineNumber, string Text, long ByteOffset);

/// <summary>
/// Represents a 1-based inclusive line/column selection range.
/// </summary>
public readonly record struct TextSelectionRange(
    int StartLine,
    int EndLine,
    int? StartColumn = null,
    int? EndColumn = null)
{
    public bool IsValid => StartLine >= 1 && EndLine >= 1;

    public TextSelectionRange Normalize()
    {
        if (StartLine <= EndLine)
        {
            return this;
        }

        return new TextSelectionRange(EndLine, StartLine, EndColumn, StartColumn);
    }

    public bool ContainsLine(int lineNumber)
    {
        var norm = Normalize();
        return lineNumber >= norm.StartLine && lineNumber <= norm.EndLine;
    }
}
