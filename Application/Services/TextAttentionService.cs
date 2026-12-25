using System.IO;
using System.Text;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Pure service for managing, comparing, and applying Attention Lines across text files sharing the same name.
/// All line numbers are 1-based.
/// </summary>
public static class TextAttentionService
{
    public static string GetFileNameKey(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return string.Empty;
        return Path.GetFileName(filePath.Trim());
    }

    /// <summary>
    /// Parses a line specification string such as "1, 3, 5-8; 12" into sorted, distinct 1-based line numbers.
    /// </summary>
    public static List<int> ParseLineNumbersSpec(string? spec)
    {
        var result = new SortedSet<int>();
        if (string.IsNullOrWhiteSpace(spec))
        {
            return [];
        }

        string[] tokens = spec.Split([',', ';', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        foreach (string rawToken in tokens)
        {
            string token = rawToken.Trim();
            if (token.Length == 0) continue;

            int dashIdx = token.IndexOf('-');
            if (dashIdx > 0 && dashIdx < token.Length - 1)
            {
                if (int.TryParse(token[..dashIdx].Trim(), out int start) &&
                    int.TryParse(token[(dashIdx + 1)..].Trim(), out int end) &&
                    start > 0 && end > 0)
                {
                    int min = Math.Min(start, end);
                    int max = Math.Max(start, end);
                    // Guard against accidental huge ranges
                    if ((long)max - min > 100_000) continue;
                    for (int n = min; n <= max; n++)
                    {
                        result.Add(n);
                    }
                }
            }
            else if (int.TryParse(token, out int single) && single > 0)
            {
                result.Add(single);
            }
        }

        return [.. result];
    }

    /// <summary>
    /// Formats sorted line numbers compactly (e.g., [1, 3, 4, 5, 8] => "1, 3-5, 8").
    /// </summary>
    public static string FormatLineNumbersSpec(IEnumerable<int>? lineNumbers)
    {
        if (lineNumbers is null) return string.Empty;
        var sorted = lineNumbers.Where(n => n > 0).Distinct().Order().ToList();
        if (sorted.Count == 0) return string.Empty;

        var parts = new List<string>();
        int start = sorted[0];
        int prev = sorted[0];

        for (int i = 1; i < sorted.Count; i++)
        {
            int cur = sorted[i];
            if (cur == prev + 1)
            {
                prev = cur;
                continue;
            }

            parts.Add(start == prev ? start.ToString() : $"{start}-{prev}");
            start = cur;
            prev = cur;
        }

        parts.Add(start == prev ? start.ToString() : $"{start}-{prev}");
        return string.Join(", ", parts);
    }

    /// <summary>
    /// Compares attention lines between a source file and the current target file by 1-based line number.
    /// </summary>
    public static AttentionLineCompareSummary CompareLines(
        IReadOnlyCollection<int> attentionLines,
        string? sourceFilePath,
        bool isCurrentFileSource,
        Func<int, string?>? getSourceLine,
        Func<int, string?> getTargetLine)
    {
        var sorted = attentionLines.Where(n => n > 0).Distinct().Order().ToList();
        var statuses = new Dictionary<int, AttentionLineComparisonStatus>(sorted.Count);

        int matched = 0;
        int different = 0;
        int missingInSource = 0;
        int missingInTarget = 0;

        foreach (int lineNum in sorted)
        {
            if (isCurrentFileSource)
            {
                statuses[lineNum] = AttentionLineComparisonStatus.IsSource;
                continue;
            }

            if (getSourceLine is null || string.IsNullOrWhiteSpace(sourceFilePath))
            {
                statuses[lineNum] = AttentionLineComparisonStatus.NoSource;
                continue;
            }

            string? srcText = getSourceLine(lineNum);
            string? tgtText = getTargetLine(lineNum);

            if (srcText is null && tgtText is null)
            {
                statuses[lineNum] = AttentionLineComparisonStatus.MissingInSource;
                missingInSource++;
            }
            else if (srcText is null)
            {
                statuses[lineNum] = AttentionLineComparisonStatus.MissingInSource;
                missingInSource++;
            }
            else if (tgtText is null)
            {
                statuses[lineNum] = AttentionLineComparisonStatus.MissingInTarget;
                missingInTarget++;
            }
            else if (string.Equals(srcText, tgtText, StringComparison.Ordinal))
            {
                statuses[lineNum] = AttentionLineComparisonStatus.Match;
                matched++;
            }
            else
            {
                statuses[lineNum] = AttentionLineComparisonStatus.Different;
                different++;
            }
        }

        return new AttentionLineCompareSummary(
            TotalAttentionLines: sorted.Count,
            MatchedCount: matched,
            DifferentCount: different,
            MissingInSourceCount: missingInSource,
            MissingInTargetCount: missingInTarget,
            IsCurrentFileSource: isCurrentFileSource,
            SourceFilePath: sourceFilePath,
            LineStatuses: statuses);
    }

    /// <summary>
    /// Applies attention lines from a source file onto target text by 1-based source line index.
    /// In Paste mode, overwrites target lines at each index (padding blank lines if needed).
    /// In Insert mode, inserts lines in ascending index order so each inserted line lands at its exact source 1-based index.
    /// </summary>
    public static AttentionLineApplyResult ApplyAttentionLines(
        string targetText,
        IReadOnlyCollection<int> attentionLines,
        Func<int, string?> getSourceLine,
        AttentionLineApplyMode mode)
    {
        ArgumentNullException.ThrowIfNull(getSourceLine);

        string safeTarget = targetText ?? string.Empty;
        string eol = DetectLineEnding(safeTarget);
        var (lines, hadTrailingNewline) = SplitLines(safeTarget);

        var sortedLines = attentionLines
            .Where(n => n > 0)
            .Distinct()
            .Order()
            .ToList();

        int appliedCount = 0;
        int paddedCount = 0;
        var affected = new List<int>(sortedLines.Count);

        foreach (int lineNum in sortedLines)
        {
            string? srcLine = getSourceLine(lineNum);
            if (srcLine is null) continue;

            if (mode == AttentionLineApplyMode.Paste)
            {
                while (lines.Count < lineNum)
                {
                    lines.Add(string.Empty);
                    paddedCount++;
                }

                lines[lineNum - 1] = srcLine;
                affected.Add(lineNum);
                appliedCount++;
            }
            else
            {
                while (lines.Count < lineNum - 1)
                {
                    lines.Add(string.Empty);
                    paddedCount++;
                }

                lines.Insert(lineNum - 1, srcLine);
                affected.Add(lineNum);
                appliedCount++;
            }
        }

        if (appliedCount == 0)
        {
            return new AttentionLineApplyResult(safeTarget, 0, 0, []);
        }

        var sb = new StringBuilder(safeTarget.Length + appliedCount * 32);
        for (int i = 0; i < lines.Count; i++)
        {
            if (i > 0) sb.Append(eol);
            sb.Append(lines[i]);
        }

        if (hadTrailingNewline)
        {
            sb.Append(eol);
        }

        return new AttentionLineApplyResult(sb.ToString(), appliedCount, paddedCount, affected);
    }

    private static string DetectLineEnding(string text)
    {
        int crlfIdx = text.IndexOf("\r\n", StringComparison.Ordinal);
        if (crlfIdx >= 0) return "\r\n";
        int lfIdx = text.IndexOf('\n');
        if (lfIdx >= 0) return "\n";
        int crIdx = text.IndexOf('\r');
        if (crIdx >= 0) return "\r";
        return Environment.NewLine;
    }

    private static (List<string> Lines, bool HadTrailingNewline) SplitLines(string text)
    {
        if (text.Length == 0)
        {
            return ([], false);
        }

        string normalized = text.Replace("\r\n", "\n").Replace("\r", "\n");
        bool trailing = normalized.EndsWith('\n');
        if (trailing)
        {
            normalized = normalized[..^1];
        }

        if (normalized.Length == 0)
        {
            return ([string.Empty], trailing);
        }

        return ([.. normalized.Split('\n')], trailing);
    }
}
