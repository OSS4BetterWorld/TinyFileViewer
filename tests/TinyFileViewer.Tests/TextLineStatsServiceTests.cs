using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;
using Xunit;

namespace TinyFileViewer.Tests;

public class TextLineStatsServiceTests
{
    private sealed class FakeLineSource(params string[] lines) : ILineIndexedFileSource
    {
        public string FilePath => "sample.txt";
        public string EncodingName => "UTF-8";
        public long SizeBytes => 0;
        public int LineCount => lines.Length;
        public TextLine GetLine(int oneBasedLineNumber) => new(oneBasedLineNumber, lines[oneBasedLineNumber - 1], 0);
        public IReadOnlyList<TextLine> GetLines(int startOneBasedLine, int count) =>
            Enumerable.Range(startOneBasedLine, count).Select(GetLine).ToList();
        public Task<string> GetFullTextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(string.Join("\n", lines));
        public Task<string> GetRangeTextAsync(TextSelectionRange range, CancellationToken cancellationToken = default) =>
            Task.FromResult(string.Empty);
        public CacheStats GetCacheStats() => new(0, 0, 0, 0);
        public void Dispose() { }
    }

    [Fact]
    public void ComputeMaxLineLength_FromSource_ReturnsFirstLongestLineAndLength()
    {
        using var source = new FakeLineSource("short", "1234567890", "mid", "abcdefghij");
        var info = TextLineStatsService.ComputeMaxLineLength(source);

        Assert.Equal(2, info.LineNumber);
        Assert.Equal(10, info.Length);
    }

    [Fact]
    public void ComputeMaxLineLength_FromEmptySource_ReturnsZero()
    {
        using var source = new FakeLineSource();
        var info = TextLineStatsService.ComputeMaxLineLength(source);

        Assert.Equal(0, info.LineNumber);
        Assert.Equal(0, info.Length);
    }

    [Theory]
    [InlineData("a\nbbbb\ncc", 2, 4)]
    [InlineData("first\r\nsecond-line\r\nthird", 2, 11)]
    [InlineData("single", 1, 6)]
    [InlineData("", 1, 0)]
    public void ComputeMaxLineLength_FromText_HandlesLineEndings(string text, int expectedLine, int expectedLength)
    {
        var info = TextLineStatsService.ComputeMaxLineLength(text);

        Assert.Equal(expectedLine, info.LineNumber);
        Assert.Equal(expectedLength, info.Length);
    }
}
