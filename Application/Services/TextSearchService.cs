using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Pure-C# text search engine and inline segment splitter for syntax + search match highlighting.
/// </summary>
public static class TextSearchService
{
    public const int DefaultMaxMatches = 50_000;

    /// <summary>
    /// Finds all non-overlapping occurrences of <paramref name="query"/> within <paramref name="lineText"/>.
    /// </summary>
    public static IReadOnlyList<TextMatchSpan> FindMatchesInLine(
        string? lineText,
        string? query,
        StringComparison comparison = StringComparison.OrdinalIgnoreCase)
    {
        if (string.IsNullOrEmpty(lineText) || string.IsNullOrEmpty(query))
        {
            return [];
        }

        var matches = new List<TextMatchSpan>();
        int index = 0;
        while (index <= lineText.Length - query.Length)
        {
            int found = lineText.IndexOf(query, index, comparison);
            if (found < 0)
            {
                break;
            }

            matches.Add(new TextMatchSpan(found, query.Length));
            index = found + query.Length;
        }

        return matches;
    }

    /// <summary>
    /// Scans all lines of <paramref name="source"/> and returns all matches up to <paramref name="maxMatches"/>.
    /// </summary>
    public static IReadOnlyList<TextSearchMatch> FindAllMatches(
        ILineIndexedFileSource source,
        string? query,
        StringComparison comparison = StringComparison.OrdinalIgnoreCase,
        int maxMatches = DefaultMaxMatches)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (string.IsNullOrEmpty(query) || source.LineCount <= 0 || maxMatches <= 0)
        {
            return [];
        }

        var results = new List<TextSearchMatch>();
        int totalLines = source.LineCount;

        for (int lineNum = 1; lineNum <= totalLines; lineNum++)
        {
            string text = source.GetLine(lineNum).Text;
            if (string.IsNullOrEmpty(text) || text.Length < query.Length)
            {
                continue;
            }

            int index = 0;
            while (index <= text.Length - query.Length)
            {
                int found = text.IndexOf(query, index, comparison);
                if (found < 0)
                {
                    break;
                }

                results.Add(new TextSearchMatch(lineNum, found, query.Length));
                if (results.Count >= maxMatches)
                {
                    return results;
                }

                index = found + query.Length;
            }
        }

        return results;
    }

    /// <summary>
    /// Computes the next (or previous) match index with wrap-around.
    /// </summary>
    public static int GetNextMatchIndex(int currentIndex, int totalMatches, bool forward = true)
    {
        if (totalMatches <= 0)
        {
            return -1;
        }

        if (currentIndex < 0 || currentIndex >= totalMatches)
        {
            return forward ? 0 : totalMatches - 1;
        }

        return forward
            ? (currentIndex + 1) % totalMatches
            : (currentIndex - 1 + totalMatches) % totalMatches;
    }

    /// <summary>
    /// Splits syntax tokens at search match boundaries so both syntax foreground colors and
    /// search match background highlights can be rendered together without losing either.
    /// </summary>
    public static IReadOnlyList<StyledTextSegment> SplitTokensWithMatches(
        int textLength,
        IReadOnlyList<SyntaxToken>? tokens,
        IReadOnlyList<TextMatchSpan>? matches,
        int? activeMatchStart = null)
    {
        if (textLength <= 0)
        {
            return [];
        }

        IReadOnlyList<SyntaxToken> effectiveTokens = tokens is { Count: > 0 }
            ? tokens
            : [new SyntaxToken(0, textLength, SyntaxTokenKind.Plain)];

        if (matches is null || matches.Count == 0)
        {
            var plainSegments = new List<StyledTextSegment>(effectiveTokens.Count);
            foreach (var token in effectiveTokens)
            {
                if (token.Length <= 0 || token.Start >= textLength) continue;
                int len = Math.Min(token.Length, textLength - token.Start);
                plainSegments.Add(new StyledTextSegment(token.Start, len, token.Kind, false, false));
            }
            return plainSegments;
        }

        var segments = new List<StyledTextSegment>(effectiveTokens.Count + matches.Count * 2);
        int matchIdx = 0;

        foreach (var token in effectiveTokens)
        {
            if (token.Length <= 0 || token.Start >= textLength) continue;
            int tokenStart = token.Start;
            int tokenEnd = Math.Min(token.Start + token.Length, textLength);
            int cursor = tokenStart;

            while (matchIdx < matches.Count && matches[matchIdx].Start + matches[matchIdx].Length <= tokenStart)
            {
                matchIdx++;
            }

            int scanIdx = matchIdx;
            while (scanIdx < matches.Count && cursor < tokenEnd)
            {
                var match = matches[scanIdx];
                int matchStart = match.Start;
                int matchEnd = Math.Min(match.Start + match.Length, textLength);

                if (matchStart >= tokenEnd)
                {
                    break;
                }

                if (matchEnd <= cursor)
                {
                    scanIdx++;
                    continue;
                }

                if (matchStart > cursor)
                {
                    segments.Add(new StyledTextSegment(cursor, matchStart - cursor, token.Kind, false, false));
                    cursor = matchStart;
                }

                int overlapEnd = Math.Min(matchEnd, tokenEnd);
                if (overlapEnd > cursor)
                {
                    bool isCurrent = activeMatchStart.HasValue && activeMatchStart.Value == matchStart;
                    segments.Add(new StyledTextSegment(cursor, overlapEnd - cursor, token.Kind, true, isCurrent));
                    cursor = overlapEnd;
                }

                if (matchEnd <= tokenEnd)
                {
                    scanIdx++;
                }
                else
                {
                    break;
                }
            }

            if (cursor < tokenEnd)
            {
                segments.Add(new StyledTextSegment(cursor, tokenEnd - cursor, token.Kind, false, false));
            }
        }

        return segments;
    }
}
