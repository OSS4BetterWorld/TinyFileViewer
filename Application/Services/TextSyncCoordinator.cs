using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Coordinates cursor synchronization across open text tabs with a re-entrancy guard
/// and pure line/column clamping helpers.
/// </summary>
public sealed class TextSyncCoordinator
{
    private bool _isSyncing;

    public bool IsEnabled { get; set; }
    public TextCursorPosition? LastPosition { get; private set; }

    /// <summary>
    /// Broadcasts a cursor change from a source tab to all other target tabs when enabled.
    /// Re-entrant calls triggered while applying synced positions are ignored.
    /// </summary>
    public bool TryBroadcast<TTarget>(
        TTarget source,
        TextCursorPosition position,
        IEnumerable<TTarget> targets,
        Action<TTarget, TextCursorPosition> applyPosition)
        where TTarget : class
    {
        if (!IsEnabled || _isSyncing)
        {
            return false;
        }

        LastPosition = position;
        _isSyncing = true;
        try
        {
            foreach (TTarget target in targets)
            {
                if (ReferenceEquals(target, source))
                {
                    continue;
                }

                applyPosition(target, position);
            }

            return true;
        }
        finally
        {
            _isSyncing = false;
        }
    }

    public void ClearLastPosition() => LastPosition = null;

    /// <summary>
    /// Clamps a 0-based line index to a target document's line count.
    /// Returns -1 when the target document has no lines.
    /// </summary>
    public static int ComputeTargetLineIndex(int targetLineCount, int sourceLineIndex)
    {
        if (targetLineCount <= 0)
        {
            return -1;
        }

        return Math.Clamp(sourceLineIndex, 0, targetLineCount - 1);
    }

    /// <summary>
    /// Computes a clamped character caret index in targetText for the given 0-based line and column.
    /// Handles both LF and CRLF line endings without splitting the entire text.
    /// </summary>
    public static int ComputeTargetCaretIndex(string targetText, int targetLineIndex, int targetColumnIndex)
    {
        if (string.IsNullOrEmpty(targetText))
        {
            return 0;
        }

        int desiredLine = Math.Max(0, targetLineIndex);
        int desiredCol = Math.Max(0, targetColumnIndex);

        int currentLine = 0;
        int lineStart = 0;
        int length = targetText.Length;

        for (int i = 0; i < length; i++)
        {
            if (targetText[i] == '\n')
            {
                if (currentLine == desiredLine)
                {
                    int lineEnd = (i > lineStart && targetText[i - 1] == '\r') ? i - 1 : i;
                    int lineLength = lineEnd - lineStart;
                    return lineStart + Math.Min(desiredCol, lineLength);
                }

                currentLine++;
                lineStart = i + 1;
            }
        }

        // We are on the last line (or desiredLine exceeds total lines -> clamp to last line).
        int lastLineEnd = (length > lineStart && targetText[length - 1] == '\r') ? length - 1 : length;
        int lastLineLength = lastLineEnd - lineStart;
        return lineStart + Math.Min(desiredCol, lastLineLength);
    }
}
