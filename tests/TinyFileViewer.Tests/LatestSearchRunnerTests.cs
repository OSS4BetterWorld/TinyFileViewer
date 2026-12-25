using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Tests;

public sealed class LatestSearchRunnerTests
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
        public Task<string> GetRangeTextAsync(TextSelectionRange range, CancellationToken ct = default) => Task.FromResult(string.Empty);
        public Task<string> GetFullTextAsync(CancellationToken ct = default) => Task.FromResult(string.Join('\n', _lines));
        public CacheStats GetCacheStats() => new(0, 0, 0, 0);
        public void Dispose() { }
    }

    [Fact]
    public async Task RunAsync_CancelsPreviousSearchWhenNewSearchStarts()
    {
        using var runner = new LatestSearchRunner();
        using var firstStarted = new ManualResetEventSlim(false);
        var firstWasCanceled = false;

        Task<(bool Completed, string? Result)> firstTask = runner.RunAsync(token =>
        {
            firstStarted.Set();
            try
            {
                token.WaitHandle.WaitOne(TimeSpan.FromSeconds(5));
                token.ThrowIfCancellationRequested();
                return "first";
            }
            catch (OperationCanceledException)
            {
                firstWasCanceled = true;
                throw;
            }
        });

        Assert.True(firstStarted.Wait(TimeSpan.FromSeconds(2)));

        var secondResult = await runner.RunAsync(token =>
        {
            token.ThrowIfCancellationRequested();
            return "second";
        });

        var firstResult = await firstTask;

        Assert.False(firstResult.Completed);
        Assert.True(firstWasCanceled);
        Assert.True(secondResult.Completed);
        Assert.Equal("second", secondResult.Result);
    }

    [Fact]
    public async Task Cancel_AbortsActiveSearch()
    {
        using var runner = new LatestSearchRunner();
        using var started = new ManualResetEventSlim(false);

        Task<(bool Completed, int Result)> task = runner.RunAsync(token =>
        {
            started.Set();
            token.WaitHandle.WaitOne(TimeSpan.FromSeconds(5));
            token.ThrowIfCancellationRequested();
            return 42;
        });

        Assert.True(started.Wait(TimeSpan.FromSeconds(2)));
        runner.Cancel();

        var outcome = await task;
        Assert.False(outcome.Completed);
    }

    [Fact]
    public void ExecuteSearch_SinglePass_ReturnsMatchesAndFilteredLines_AndHonorsCancellation()
    {
        using var source = new FakeLineSource(
            "INFO boot",
            "ERROR disk full",
            "WARN retry",
            "ERROR retry failed");

        TextSearchResult includeOr = TextSearchService.ExecuteSearch(
            source, ["ERROR", "retry"], SearchFilterMode.IncludeOnly, SearchMatchLogic.Any);
        Assert.Equal([2, 3, 4], includeOr.FilteredLineNumbers!);
        Assert.Equal(4, includeOr.Matches.Count);

        TextSearchResult includeAnd = TextSearchService.ExecuteSearch(
            source, ["ERROR", "retry"], SearchFilterMode.IncludeOnly, SearchMatchLogic.All);
        Assert.Equal([4], includeAnd.FilteredLineNumbers!);
        Assert.Equal(2, includeAnd.Matches.Count);

        TextSearchResult excludeOr = TextSearchService.ExecuteSearch(
            source, ["ERROR", "retry"], SearchFilterMode.ExcludeOnly, SearchMatchLogic.Any);
        Assert.Equal([1], excludeOr.FilteredLineNumbers!);
        Assert.Empty(excludeOr.Matches);

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            TextSearchService.ExecuteSearch(source, ["ERROR"], SearchFilterMode.All, cancellationToken: cts.Token));
    }

    [Fact]
    public void TabularFilterService_HonorsCancellation()
    {
        string[] headers = ["Id", "Name"];
        string[][] rows = [["1", "Alice"], ["2", "Bob"]];
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            TabularFilterService.Evaluate(
                headers, rows.Length, headers.Length, r => rows[r],
                ["Alice"], SearchFilterMode.IncludeOnly, TabularFilterTarget.Rows,
                cancellationToken: cts.Token));
    }
}
