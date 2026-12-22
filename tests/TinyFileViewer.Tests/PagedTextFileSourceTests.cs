using System.IO;
using System.Text;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Files;
using TinyFileViewer.Presentation.Virtualization;

namespace TinyFileViewer.Tests;

public class PagedTextFileSourceTests : IDisposable
{
    private readonly string _tempDir;

    public PagedTextFileSourceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TinyFileViewerTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task LargeFile_RandomAccessAndCacheHits_WorkWithoutFullLoad()
    {
        string path = Path.Combine(_tempDir, "large.txt");
        const int totalLines = 10_000;
        await File.WriteAllLinesAsync(path, Enumerable.Range(1, totalLines).Select(i => $"Line-{i:D5}: payload data {i * 2}"), Encoding.UTF8);

        using var source = await PagedTextFileSource.OpenAsync(path, pageSize: 100, cacheCapacity: 4);
        Assert.Equal(totalLines, source.LineCount);

        // Seek near end, middle, start
        Assert.Equal("Line-09999: payload data 19998", source.GetLine(9999).Text);
        Assert.Equal("Line-05000: payload data 10000", source.GetLine(5000).Text);
        Assert.Equal("Line-00001: payload data 2", source.GetLine(1).Text);

        // Second access to same page should be a cache hit
        _ = source.GetLine(2);
        var stats = source.GetCacheStats();
        Assert.True(stats.Hits >= 1);
        Assert.True(stats.CachedPages <= 4);

        // Virtualizing list adapter
        var virtualList = new VirtualizingTextLineList(source);
        Assert.Equal(totalLines, virtualList.Count);
        Assert.Equal(5000, virtualList[4999].LineNumber);
    }

    [Fact]
    public async Task GetRangeTextAsync_ExtractsSectionAndColumnsAccurately()
    {
        string path = Path.Combine(_tempDir, "sample.txt");
        await File.WriteAllLinesAsync(path, ["Alpha Beta", "Gamma Delta", "Epsilon Zeta"], new UTF8Encoding(true));

        using var source = await PagedTextFileSource.OpenAsync(path, pageSize: 10, cacheCapacity: 2);

        string multiLine = await source.GetRangeTextAsync(new TextSelectionRange(3, 2)); // reversed order normalized
        Assert.Equal($"Gamma Delta{Environment.NewLine}Epsilon Zeta", multiLine);

        string singleSlice = await source.GetRangeTextAsync(new TextSelectionRange(1, 1, 6, 10));
        Assert.Equal("Beta", singleSlice);

        string full = await source.GetFullTextAsync();
        Assert.Contains("Alpha Beta", full);
        Assert.Contains("Epsilon Zeta", full);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
