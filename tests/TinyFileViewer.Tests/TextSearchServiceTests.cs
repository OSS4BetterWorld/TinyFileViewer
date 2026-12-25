using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Tests;

public sealed class TextSearchServiceTests
{
    private sealed class FakeLineSource : ILineIndexedFileSource
    {
        private readonly string[] _lines;

        public FakeLineSource(params string[] lines)
        {
            _lines = lines;
        }

        public string FilePath => "test.txt";
        public string EncodingName => "UTF-8";
        public long SizeBytes => 0;
        public int LineCount => _lines.Length;

        public TextLine GetLine(int oneBasedLineNumber)
            => new(oneBasedLineNumber, _lines[oneBasedLineNumber - 1], 0);

        public IReadOnlyList<TextLine> GetLines(int startOneBasedLine, int count) => [];

        public Task<string> GetRangeTextAsync(TextSelectionRange range, CancellationToken ct = default)
            => Task.FromResult(string.Empty);

        public Task<string> GetFullTextAsync(CancellationToken ct = default)
            => Task.FromResult(string.Join('\n', _lines));

        public CacheStats GetCacheStats() => new(0, 0, 0, 0);
        public void Dispose() { }
    }

    [Fact]
    public void FindMatchesInLine_FindsAllNonOverlappingMatches()
    {
        var matches = TextSearchService.FindMatchesInLine("foo bar FOO baz foo", "foo");
        Assert.Equal(3, matches.Count);
        Assert.Equal(new TextMatchSpan(0, 3), matches[0]);
        Assert.Equal(new TextMatchSpan(8, 3), matches[1]);
        Assert.Equal(new TextMatchSpan(16, 3), matches[2]);
    }

    [Fact]
    public void FindMatchesInLine_RespectsCaseSensitivity()
    {
        var matches = TextSearchService.FindMatchesInLine("Foo foo FOO", "foo", StringComparison.Ordinal);
        Assert.Single(matches);
        Assert.Equal(new TextMatchSpan(4, 3), matches[0]);
    }

    [Fact]
    public void FindMatchesInLine_HandlesNonOverlappingRepeatedPattern()
    {
        var matches = TextSearchService.FindMatchesInLine("aaaa", "aa");
        Assert.Equal(2, matches.Count);
        Assert.Equal(new TextMatchSpan(0, 2), matches[0]);
        Assert.Equal(new TextMatchSpan(2, 2), matches[1]);
    }

    [Fact]
    public void FindAllMatches_ScansLinesAndRespectsMaxMatches()
    {
        using var source = new FakeLineSource(
            "alpha beta alpha",
            "gamma",
            "alpha delta alpha");

        var all = TextSearchService.FindAllMatches(source, "alpha");
        Assert.Equal(4, all.Count);
        Assert.Equal(new TextSearchMatch(1, 0, 5), all[0]);
        Assert.Equal(new TextSearchMatch(1, 11, 5), all[1]);
        Assert.Equal(new TextSearchMatch(3, 0, 5), all[2]);
        Assert.Equal(new TextSearchMatch(3, 12, 5), all[3]);

        var capped = TextSearchService.FindAllMatches(source, "alpha", maxMatches: 2);
        Assert.Equal(2, capped.Count);
    }

    [Fact]
    public void GetNextMatchIndex_WrapsForwardAndBackward()
    {
        Assert.Equal(-1, TextSearchService.GetNextMatchIndex(0, 0, forward: true));
        Assert.Equal(0, TextSearchService.GetNextMatchIndex(-1, 3, forward: true));
        Assert.Equal(2, TextSearchService.GetNextMatchIndex(-1, 3, forward: false));
        Assert.Equal(1, TextSearchService.GetNextMatchIndex(0, 3, forward: true));
        Assert.Equal(0, TextSearchService.GetNextMatchIndex(2, 3, forward: true));
        Assert.Equal(2, TextSearchService.GetNextMatchIndex(0, 3, forward: false));
        Assert.Equal(1, TextSearchService.GetNextMatchIndex(2, 3, forward: false));
    }

    [Fact]
    public void SplitTokensWithMatches_SplitsPlainTextAndMarksActiveMatch()
    {
        var matches = new[] { new TextMatchSpan(0, 3), new TextMatchSpan(8, 3) };
        var segments = TextSearchService.SplitTokensWithMatches(
            textLength: 11,
            tokens: null,
            matches: matches,
            activeMatchStart: 8);

        Assert.Equal(3, segments.Count);
        Assert.Equal(new StyledTextSegment(0, 3, SyntaxTokenKind.Plain, true, false), segments[0]);
        Assert.Equal(new StyledTextSegment(3, 5, SyntaxTokenKind.Plain, false, false), segments[1]);
        Assert.Equal(new StyledTextSegment(8, 3, SyntaxTokenKind.Plain, true, true), segments[2]);
    }

    [Fact]
    public void SplitTokensWithMatches_SplitsAcrossMultipleSyntaxTokens()
    {
        // "var count = 1;"
        var tokens = new[]
        {
            new SyntaxToken(0, 3, SyntaxTokenKind.Keyword),
            new SyntaxToken(3, 1, SyntaxTokenKind.Plain),
            new SyntaxToken(4, 5, SyntaxTokenKind.Plain),
            new SyntaxToken(9, 3, SyntaxTokenKind.Operator),
            new SyntaxToken(12, 1, SyntaxTokenKind.Number),
            new SyntaxToken(13, 1, SyntaxTokenKind.Plain)
        };
        // Match "r cou" at [2..7)
        var matches = new[] { new TextMatchSpan(2, 5) };

        var segments = TextSearchService.SplitTokensWithMatches(
            textLength: 14,
            tokens: tokens,
            matches: matches,
            activeMatchStart: 2);

        Assert.Equal(8, segments.Count);
        Assert.Equal(new StyledTextSegment(0, 2, SyntaxTokenKind.Keyword, false, false), segments[0]);
        Assert.Equal(new StyledTextSegment(2, 1, SyntaxTokenKind.Keyword, true, true), segments[1]);
        Assert.Equal(new StyledTextSegment(3, 1, SyntaxTokenKind.Plain, true, true), segments[2]);
        Assert.Equal(new StyledTextSegment(4, 3, SyntaxTokenKind.Plain, true, true), segments[3]);
        Assert.Equal(new StyledTextSegment(7, 2, SyntaxTokenKind.Plain, false, false), segments[4]);
        Assert.Equal(new StyledTextSegment(9, 3, SyntaxTokenKind.Operator, false, false), segments[5]);
        Assert.Equal(new StyledTextSegment(12, 1, SyntaxTokenKind.Number, false, false), segments[6]);
        Assert.Equal(new StyledTextSegment(13, 1, SyntaxTokenKind.Plain, false, false), segments[7]);
    }

    [Fact]
    public void GetFilteredLineNumbers_AllModeOrEmptyQuery_ReturnsNull()
    {
        using var source = new FakeLineSource("alpha", "beta", "gamma");

        Assert.Null(TextSearchService.GetFilteredLineNumbers(source, "alpha", SearchFilterMode.All));
        Assert.Null(TextSearchService.GetFilteredLineNumbers(source, "", SearchFilterMode.IncludeOnly));
        Assert.Null(TextSearchService.GetFilteredLineNumbers(source, (string?)null, SearchFilterMode.ExcludeOnly));
    }

    [Fact]
    public void GetFilteredLineNumbers_IncludeOnlyAndExcludeOnly_RespectCaseSensitivity()
    {
        using var source = new FakeLineSource(
            "INFO start",
            "ERROR boom",
            "info middle",
            "WARN retry",
            "error fatal");

        int[]? includeIgnoreCase = TextSearchService.GetFilteredLineNumbers(
            source, "error", SearchFilterMode.IncludeOnly, StringComparison.OrdinalIgnoreCase);
        Assert.Equal([2, 5], includeIgnoreCase);

        int[]? excludeIgnoreCase = TextSearchService.GetFilteredLineNumbers(
            source, "error", SearchFilterMode.ExcludeOnly, StringComparison.OrdinalIgnoreCase);
        Assert.Equal([1, 3, 4], excludeIgnoreCase);

        int[]? includeCaseSensitive = TextSearchService.GetFilteredLineNumbers(
            source, "ERROR", SearchFilterMode.IncludeOnly, StringComparison.Ordinal);
        Assert.Equal([2], includeCaseSensitive);

        int[]? excludeCaseSensitive = TextSearchService.GetFilteredLineNumbers(
            source, "ERROR", SearchFilterMode.ExcludeOnly, StringComparison.Ordinal);
        Assert.Equal([1, 3, 4, 5], excludeCaseSensitive);
    }

    [Fact]
    public void VirtualizingTextLineList_SupportsFilteredLineNumbers()
    {
        using var source = new FakeLineSource("line1", "line2 match", "line3", "line4 match");
        var list = new TinyFileViewer.Presentation.Virtualization.VirtualizingTextLineList(source, [2, 4]);

        Assert.Equal(2, list.Count);
        Assert.Equal(2, list[0].LineNumber);
        Assert.Equal("line2 match", list[0].Text);
        Assert.Equal(4, list[1].LineNumber);
        Assert.Equal(0, list.IndexOfLineNumber(2));
        Assert.Equal(1, list.IndexOfLineNumber(4));
        Assert.True(list.IndexOfLineNumber(1) < 0);
    }

    [Fact]
    public void ParseSearchTerms_HandlesSingleAndMultiTermDelimitersAndDedup()
    {
        Assert.Equal(["foo, bar"], TextSearchService.ParseSearchTerms("foo, bar", multiMatch: false));
        Assert.Equal(
            ["foo", "bar", "baz"],
            TextSearchService.ParseSearchTerms(" foo , bar ; FOO | baz , ", multiMatch: true, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(
            ["foo", "FOO", "bar"],
            TextSearchService.ParseSearchTerms("foo, FOO; bar", multiMatch: true, StringComparison.Ordinal));
    }

    [Fact]
    public void FindMatchesInLine_MultiTerms_ReturnsNonOverlappingSortedSpans()
    {
        var matches = TextSearchService.FindMatchesInLine(
            "INFO error WARN error_code",
            ["error", "error_code", "warn"]);

        Assert.Equal(3, matches.Count);
        Assert.Equal(new TextMatchSpan(5, 5), matches[0]);   // error
        Assert.Equal(new TextMatchSpan(11, 4), matches[1]);  // WARN
        Assert.Equal(new TextMatchSpan(16, 10), matches[2]); // error_code (longer match wins tie)
    }

    [Fact]
    public void FindAllMatches_And_GetFilteredLineNumbers_SupportOrAndLogic()
    {
        using var source = new FakeLineSource(
            "INFO startup complete",
            "ERROR database timeout",
            "WARN retry timeout",
            "ERROR retry failed");

        IReadOnlyList<string> terms = ["ERROR", "retry"];

        // OR mode
        Assert.Equal([2, 3, 4], TextSearchService.GetFilteredLineNumbers(source, terms, SearchFilterMode.IncludeOnly, SearchMatchLogic.Any)!);
        Assert.Equal([1], TextSearchService.GetFilteredLineNumbers(source, terms, SearchFilterMode.ExcludeOnly, SearchMatchLogic.Any)!);

        // AND mode
        Assert.Equal([4], TextSearchService.GetFilteredLineNumbers(source, terms, SearchFilterMode.IncludeOnly, SearchMatchLogic.All)!);
        Assert.Equal([1, 2, 3], TextSearchService.GetFilteredLineNumbers(source, terms, SearchFilterMode.ExcludeOnly, SearchMatchLogic.All)!);

        var allAndMatches = TextSearchService.FindAllMatches(source, terms, matchLogic: SearchMatchLogic.All);
        Assert.Equal(2, allAndMatches.Count);
        Assert.All(allAndMatches, m => Assert.Equal(4, m.LineNumber));
    }
}
