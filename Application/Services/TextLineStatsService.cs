using TinyFileViewer.Application.Interfaces;

namespace TinyFileViewer.Application.Services;

public readonly record struct MaxLineLengthInfo(int LineNumber, int Length);

/// <summary>
/// Computes line length statistics for text files and editor buffers.
/// </summary>
public static class TextLineStatsService
{
    public const int DefaultMaxScanLines = 250_000;

    public static MaxLineLengthInfo ComputeMaxLineLength(
        ILineIndexedFileSource source,
        int maxLinesToScan = DefaultMaxScanLines,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.LineCount <= 0)
        {
            return new MaxLineLengthInfo(0, 0);
        }

        int linesToScan = Math.Min(source.LineCount, Math.Max(1, maxLinesToScan));
        int bestLine = 1;
        int bestLength = -1;

        for (int lineNumber = 1; lineNumber <= linesToScan; lineNumber++)
        {
            if ((lineNumber & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            int length = source.GetLine(lineNumber).Text.Length;
            if (length > bestLength)
            {
                bestLength = length;
                bestLine = lineNumber;
            }
        }

        return bestLength < 0
            ? new MaxLineLengthInfo(0, 0)
            : new MaxLineLengthInfo(bestLine, bestLength);
    }

    public static MaxLineLengthInfo ComputeMaxLineLength(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return new MaxLineLengthInfo(1, 0);
        }

        int currentLine = 1;
        int currentLength = 0;
        int bestLine = 1;
        int bestLength = 0;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\r')
            {
                if (currentLength > bestLength)
                {
                    bestLength = currentLength;
                    bestLine = currentLine;
                }
                currentLength = 0;
                currentLine++;
                if (i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }
            }
            else if (c == '\n')
            {
                if (currentLength > bestLength)
                {
                    bestLength = currentLength;
                    bestLine = currentLine;
                }
                currentLength = 0;
                currentLine++;
            }
            else
            {
                currentLength++;
            }
        }

        if (currentLength > bestLength)
        {
            bestLength = currentLength;
            bestLine = currentLine;
        }

        return new MaxLineLengthInfo(bestLine, bestLength);
    }
}
