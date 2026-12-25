using System.IO;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Persistence;
using Xunit;

namespace TinyFileViewer.Tests;

public class TextAttentionServiceTests
{
    [Fact]
    public void ParseLineNumbersSpec_ParsesSinglesRangesDuplicatesAndOutOfOrder()
    {
        var lines = TextAttentionService.ParseLineNumbersSpec("10, 2-4; 3 8-6, 0, -5, abc, 12");
        Assert.Equal([2, 3, 4, 6, 7, 8, 10, 12], lines);
    }

    [Fact]
    public void FormatLineNumbersSpec_CompactsConsecutiveLinesIntoRanges()
    {
        string formatted = TextAttentionService.FormatLineNumbersSpec([12, 2, 3, 4, 7, 8, 10, 3]);
        Assert.Equal("2-4, 7-8, 10, 12", formatted);
    }

    [Fact]
    public void CompareLines_IdentifiesMatchDifferentAndMissing()
    {
        var source = new Dictionary<int, string>
        {
            [1] = "alpha",
            [2] = "beta-src",
            [3] = "gamma"
        };
        var target = new Dictionary<int, string>
        {
            [1] = "alpha",
            [2] = "beta-tgt"
        };

        var summary = TextAttentionService.CompareLines(
            attentionLines: [1, 2, 3, 5],
            sourceFilePath: @"C:\src\config.ini",
            isCurrentFileSource: false,
            getSourceLine: n => source.TryGetValue(n, out var s) ? s : null,
            getTargetLine: n => target.TryGetValue(n, out var t) ? t : null);

        Assert.Equal(4, summary.TotalAttentionLines);
        Assert.Equal(1, summary.MatchedCount);
        Assert.Equal(1, summary.DifferentCount);
        Assert.Equal(1, summary.MissingInTargetCount);
        Assert.Equal(1, summary.MissingInSourceCount);
        Assert.Equal(AttentionLineComparisonStatus.Match, summary.LineStatuses[1]);
        Assert.Equal(AttentionLineComparisonStatus.Different, summary.LineStatuses[2]);
        Assert.Equal(AttentionLineComparisonStatus.MissingInTarget, summary.LineStatuses[3]);
        Assert.Equal(AttentionLineComparisonStatus.MissingInSource, summary.LineStatuses[5]);
    }

    [Fact]
    public void CompareLines_MarksIsSourceWhenCurrentFileIsSource()
    {
        var summary = TextAttentionService.CompareLines(
            attentionLines: [2, 4],
            sourceFilePath: @"C:\src\config.ini",
            isCurrentFileSource: true,
            getSourceLine: null,
            getTargetLine: _ => "line");

        Assert.True(summary.IsCurrentFileSource);
        Assert.Equal(AttentionLineComparisonStatus.IsSource, summary.LineStatuses[2]);
        Assert.Equal(AttentionLineComparisonStatus.IsSource, summary.LineStatuses[4]);
    }

    [Fact]
    public void ApplyAttentionLines_PasteOverwritesAtSourceLineIndexAndPads()
    {
        string target = "t1\nt2";
        var source = new Dictionary<int, string>
        {
            [2] = "src2",
            [4] = "src4"
        };

        var result = TextAttentionService.ApplyAttentionLines(
            target,
            [4, 2],
            n => source.TryGetValue(n, out var s) ? s : null,
            AttentionLineApplyMode.Paste);

        Assert.Equal(2, result.AppliedCount);
        Assert.Equal(2, result.PaddedBlankLines);
        Assert.Equal("t1\nsrc2\n\nsrc4", result.UpdatedText);
    }

    [Fact]
    public void ApplyAttentionLines_InsertPlacesLinesAtExactSourceLineIndices()
    {
        string target = "X\nY\nZ";
        var source = new Dictionary<int, string>
        {
            [2] = "B",
            [4] = "D"
        };

        var result = TextAttentionService.ApplyAttentionLines(
            target,
            [4, 2],
            n => source.TryGetValue(n, out var s) ? s : null,
            AttentionLineApplyMode.Insert);

        Assert.Equal(2, result.AppliedCount);
        Assert.Equal(0, result.PaddedBlankLines);
        // Line 1: X, Line 2: B (inserted), Line 3: Y, Line 4: D (inserted), Line 5: Z
        Assert.Equal("X\nB\nY\nD\nZ", result.UpdatedText);
    }

    [Fact]
    public void ApplyAttentionLines_PreservesCrLfAndTrailingNewline()
    {
        string target = "a\r\nb\r\n";
        var source = new Dictionary<int, string> { [2] = "B" };

        var result = TextAttentionService.ApplyAttentionLines(
            target,
            [2],
            n => source.TryGetValue(n, out var s) ? s : null,
            AttentionLineApplyMode.Paste);

        Assert.Equal("a\r\nB\r\n", result.UpdatedText);
    }

    [Fact]
    public void JsonAppDataStore_PersistsAttentionConfigByFileNameCaseInsensitive()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"tfv_attn_{Guid.NewGuid():N}.json");
        try
        {
            var store = new JsonAppDataStore(tempPath);
            store.Load();

            store.SaveTextAttentionConfig("Config.INI", new TextAttentionConfig
            {
                AttentionLines = [5, 2, 2, 0, -1],
                SourceFilePath = @"C:\env\src\Config.ini"
            });

            var reloaded = new JsonAppDataStore(tempPath);
            reloaded.Load();

            var cfg = reloaded.GetTextAttentionConfig("config.ini");
            Assert.Equal([2, 5], cfg.AttentionLines);
            Assert.Equal(Path.GetFullPath(@"C:\env\src\Config.ini"), cfg.SourceFilePath);

            // Clearing removes the entry cleanly
            reloaded.SaveTextAttentionConfig("CONFIG.INI", new TextAttentionConfig());
            Assert.Empty(reloaded.GetTextAttentionConfig("config.ini").AttentionLines);
            Assert.Null(reloaded.GetTextAttentionConfig("config.ini").SourceFilePath);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }
}
