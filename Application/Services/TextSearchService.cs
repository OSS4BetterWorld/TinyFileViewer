using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Pure-C# text search engine and inline segment splitter for syntax + search match highlighting.
/// </summary>
public static class TextSearchService
{
    public const int DefaultMaxMatches = 50_000;
    private static readonly char[] MultiTermDelimiters = [',', ';', '|'];

    /// <summary>
    /// Parses a search input string into one or more search terms.
    /// When <paramref name="multiMatch"/> is true, splits on comma, semicolon, or pipe delimiters,
    /// trims whitespace, drops empty entries, and removes duplicates.
    /// </summary>
    public static IReadOnlyList<string> ParseSearchTerms(
        string? query,
        bool multiMatch,
        StringComparison comparison = StringComparison.OrdinalIgnoreCase)
    {
        if (string.IsNullOrEmpty(query))
        {
            return [];
        }

        if (!multiMatch)
        {
            return [query];
        }

        var comparer = comparison is StringComparison.Ordinal or StringComparison.InvariantCulture or StringComparison.CurrentCulture
            ? StringComparer.Ordinal
            : StringComparer.OrdinalIgnoreCase;
        var seen = new HashSet<string>(comparer);
        var terms = new List<string>();

        foreach (string raw in query.Split(MultiTermDelimiters, StringSplitOptions.RemoveEmptyEntries))
        {
            string trimmed = raw.Trim();
            if (trimmed.Length > 0 && seen.Add(trimmed))
            {
                terms.Add(trimmed);
            }
        }

        return terms;
    }

    /// <summary>
    /// Evaluates whether <paramref name="text"/> matches <paramref name="terms"/> using OR (<see cref="SearchMatchLogic.Any"/>)
    /// or AND (<see cref="SearchMatchLogic.All"/>) logic.
    /// </summary>
    public static bool MatchesTerms(
        string? text,
        IReadOnlyList<string> terms,
        SearchMatchLogic matchLogic = SearchMatchLogic.Any,
        StringComparison comparison = StringComparison.OrdinalIgnoreCase)
    {
        if (terms.Count == 0)
        {
            return false;
        }

        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        if (matchLogic == SearchMatchLogic.All)
        {
            for (int i = 0; i < terms.Count; i++)
            {
                if (!text.Contains(terms[i], comparison))
                {
                    return false;
                }
            }
            return true;
        }

        for (int i = 0; i < terms.Count; i++)
        {
            if (text.Contains(terms[i], comparison))
            {
                return true;
            }
        }
        return false;
    }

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
    /// Finds all non-overlapping occurrences of any term in <paramref name="queries"/> within <paramref name="lineText"/>,
    /// ordered by start offset (preferring longer matches on ties).
    /// </summary>
    public static IReadOnlyList<TextMatchSpan> FindMatchesInLine(
        string? lineText,
        IReadOnlyList<string>? queries,
        StringComparison comparison = StringComparison.OrdinalIgnoreCase)
    {
        if (string.IsNullOrEmpty(lineText) || queries is null || queries.Count == 0)
        {
            return [];
        }

        if (queries.Count == 1)
        {
            return FindMatchesInLine(lineText, queries[0], comparison);
        }

        var candidates = new List<TextMatchSpan>();
        for (int t = 0; t < queries.Count; t++)
        {
            string term = queries[t];
            if (string.IsNullOrEmpty(term) || term.Length > lineText.Length)
            {
                continue;
            }

            int index = 0;
            while (index <= lineText.Length - term.Length)
            {
                int found = lineText.IndexOf(term, index, comparison);
                if (found < 0)
                {
                    break;
                }

                candidates.Add(new TextMatchSpan(found, term.Length));
                index = found + term.Length;
            }
        }

        if (candidates.Count <= 1)
        {
            return candidates;
        }

        candidates.Sort((a, b) =>
        {
            int cmp = a.Start.CompareTo(b.Start);
            return cmp != 0 ? cmp : b.Length.CompareTo(a.Length);
        });

        var merged = new List<TextMatchSpan>(candidates.Count);
        int cursorEnd = 0;
        for (int i = 0; i < candidates.Count; i++)
        {
            var span = candidates[i];
            if (span.Start >= cursorEnd)
            {
                merged.Add(span);
                cursorEnd = span.Start + span.Length;
            }
        }

        return merged;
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
        if (string.IsNullOrEmpty(query))
        {
            return [];
        }

        return FindAllMatches(source, [query], comparison, maxMatches, SearchMatchLogic.Any);
    }

    /// <summary>
    /// Executes both match discovery and optional Include/Exclude line filtering in a single cancelable pass.
    /// </summary>
    public static TextSearchResult ExecuteSearch(
        ILineIndexedFileSource source,
        IReadOnlyList<string>? queries,
        SearchFilterMode filterMode,
        SearchMatchLogic matchLogic = SearchMatchLogic.Any,
        StringComparison comparison = StringComparison.OrdinalIgnoreCase,
        int maxMatches = DefaultMaxMatches,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (queries is null || queries.Count == 0 || source.LineCount <= 0)
        {
            return new TextSearchResult([], null);
        }

        var results = new List<TextSearchMatch>();
        List<int>? filteredLines = filterMode != SearchFilterMode.All ? new List<int>() : null;
        int totalLines = source.LineCount;
        bool collectMatches = filterMode != SearchFilterMode.ExcludeOnly && maxMatches > 0;

        for (int lineNum = 1; lineNum <= totalLines; lineNum++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string text = source.GetLine(lineNum).Text;
            bool hasMatch = false;

            if (!string.IsNullOrEmpty(text))
            {
                if (matchLogic == SearchMatchLogic.All)
                {
                    hasMatch = MatchesTerms(text, queries, SearchMatchLogic.All, comparison);
                    if (hasMatch && collectMatches && results.Count < maxMatches)
                    {
                        IReadOnlyList<TextMatchSpan> lineMatches = FindMatchesInLine(text, queries, comparison);
                        for (int i = 0; i < lineMatches.Count && results.Count < maxMatches; i++)
                        {
                            var span = lineMatches[i];
                            results.Add(new TextSearchMatch(lineNum, span.Start, span.Length));
                        }
                    }
                }
                else
                {
                    IReadOnlyList<TextMatchSpan> lineMatches = FindMatchesInLine(text, queries, comparison);
                    hasMatch = lineMatches.Count > 0;
                    if (hasMatch && collectMatches && results.Count < maxMatches)
                    {
                        for (int i = 0; i < lineMatches.Count && results.Count < maxMatches; i++)
                        {
                            var span = lineMatches[i];
                            results.Add(new TextSearchMatch(lineNum, span.Start, span.Length));
                        }
                    }
                }
            }

            if (filteredLines is not null &&
                ((filterMode == SearchFilterMode.IncludeOnly && hasMatch) ||
                 (filterMode == SearchFilterMode.ExcludeOnly && !hasMatch)))
            {
                filteredLines.Add(lineNum);
            }
        }

        return new TextSearchResult(results, filteredLines is not null ? [.. filteredLines] : null);
    }

    /// <summary>
    /// Scans all lines of <paramref name="source"/> and returns all matches for <paramref name="queries"/>
    /// up to <paramref name="maxMatches"/>, optionally restricting to lines matching ALL terms.
    /// </summary>
    public static IReadOnlyList<TextSearchMatch> FindAllMatches(
        ILineIndexedFileSource source,
        IReadOnlyList<string>? queries,
        StringComparison comparison = StringComparison.OrdinalIgnoreCase,
        int maxMatches = DefaultMaxMatches,
        SearchMatchLogic matchLogic = SearchMatchLogic.Any,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (queries is null || queries.Count == 0 || source.LineCount <= 0 || maxMatches <= 0)
        {
            return [];
        }

        var results = new List<TextSearchMatch>();
        int totalLines = source.LineCount;

        for (int lineNum = 1; lineNum <= totalLines; lineNum++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string text = source.GetLine(lineNum).Text;
            if (string.IsNullOrEmpty(text))
            {
                continue;
            }

            if (matchLogic == SearchMatchLogic.All && !MatchesTerms(text, queries, SearchMatchLogic.All, comparison))
            {
                continue;
            }

            IReadOnlyList<TextMatchSpan> lineMatches = FindMatchesInLine(text, queries, comparison);
            for (int i = 0; i < lineMatches.Count; i++)
            {
                var span = lineMatches[i];
                results.Add(new TextSearchMatch(lineNum, span.Start, span.Length));
                if (results.Count >= maxMatches)
                {
                    return results;
                }
            }
        }

        return results;
    }

    /// <summary>
    /// Computes the 1-based line numbers to display for the given search filter mode.
    /// Returns <c>null</c> when no filtering is active (<see cref="SearchFilterMode.All"/> or empty query).
    /// </summary>
    public static int[]? GetFilteredLineNumbers(
        ILineIndexedFileSource source,
        string? query,
        SearchFilterMode mode,
        StringComparison comparison = StringComparison.OrdinalIgnoreCase,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(query))
        {
            return null;
        }

        return GetFilteredLineNumbers(source, [query], mode, SearchMatchLogic.Any, comparison, cancellationToken);
    }

    /// <summary>
    /// Computes the 1-based line numbers to display for multiple search terms and match logic.
    /// Returns <c>null</c> when no filtering is active (<see cref="SearchFilterMode.All"/> or empty terms).
    /// </summary>
    public static int[]? GetFilteredLineNumbers(
        ILineIndexedFileSource source,
        IReadOnlyList<string>? queries,
        SearchFilterMode mode,
        SearchMatchLogic matchLogic = SearchMatchLogic.Any,
        StringComparison comparison = StringComparison.OrdinalIgnoreCase,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (mode == SearchFilterMode.All || queries is null || queries.Count == 0 || source.LineCount <= 0)
        {
            return null;
        }

        var lines = new List<int>();
        int totalLines = source.LineCount;

        for (int lineNum = 1; lineNum <= totalLines; lineNum++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string text = source.GetLine(lineNum).Text;
            bool hasMatch = MatchesTerms(text, queries, matchLogic, comparison);

            if ((mode == SearchFilterMode.IncludeOnly && hasMatch) ||
                (mode == SearchFilterMode.ExcludeOnly && !hasMatch))
            {
                lines.Add(lineNum);
            }
        }

        return [.. lines];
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
