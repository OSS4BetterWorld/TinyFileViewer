using System.IO;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Tests;

public class MultiFileCompareTests : IDisposable
{
    private readonly string _tempDir;
    private readonly FileTypeDetector _detector = new();
    private readonly FileCompareService _compareService = new();
    private readonly MultiFileCompareService _multiService;

    public MultiFileCompareTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TinyFileViewer_MultiCompareTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _multiService = new MultiFileCompareService(_compareService);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void SelectFiles_All_DeduplicatesAndSkipsEmpty()
    {
        var open = new[]
        {
            @"C:\a\one.txt",
            "",
            @"C:\a\ONE.txt",
            @"C:\b\two.md",
            @"C:\c\three.cs"
        };

        var result = CompareTargetSelector.SelectFiles(open, open[0], CompareGroupMode.All, _detector);

        Assert.Equal(3, result.Count);
        Assert.Equal(@"C:\a\one.txt", result[0]);
        Assert.Equal(@"C:\b\two.md", result[1]);
        Assert.Equal(@"C:\c\three.cs", result[2]);
    }

    [Fact]
    public void SelectFiles_SameType_MatchesDetectedFileKind()
    {
        var open = new[]
        {
            @"C:\a\notes.md",
            @"C:\b\data.csv",
            @"C:\c\readme.markdown",
            @"C:\d\code.cs"
        };

        var result = CompareTargetSelector.SelectFiles(open, @"C:\a\notes.md", CompareGroupMode.SameType, _detector);

        Assert.Equal(2, result.Count);
        Assert.Contains(@"C:\a\notes.md", result);
        Assert.Contains(@"C:\c\readme.markdown", result);
    }

    [Fact]
    public void SelectFiles_SameName_MatchesCaseInsensitivelyAcrossDirectories()
    {
        var open = new[]
        {
            @"C:\env1\config.json",
            @"C:\env2\CONFIG.json",
            @"C:\env3\settings.json",
            @"C:\env4\config.json"
        };

        var result = CompareTargetSelector.SelectFiles(open, @"C:\env1\config.json", CompareGroupMode.SameName, _detector);

        Assert.Equal(3, result.Count);
        Assert.Equal(@"C:\env1\config.json", result[0]);
        Assert.Equal(@"C:\env2\CONFIG.json", result[1]);
        Assert.Equal(@"C:\env4\config.json", result[2]);
    }

    [Fact]
    public void SelectFromOtherGroups_SameNameAndSameType_ExcludesCurrentGroupAndDeduplicates()
    {
        var g1 = new PinnedDocumentGroup
        {
            Id = "g1",
            Name = "Group 1",
            FilePaths = [@"C:\g1\app.log", @"C:\g1\notes.md"]
        };
        var g2 = new PinnedDocumentGroup
        {
            Id = "g2",
            Name = "Group 2",
            FilePaths = [@"C:\g2\APP.log", @"C:\g2\other.txt", @"C:\g2\data.csv"]
        };
        var g3 = new PinnedDocumentGroup
        {
            Id = "g3",
            Name = "Group 3",
            FilePaths = [@"C:\g3\app.log", @"C:\g2\APP.log", @"C:\g3\readme.md"]
        };

        var sameName = CompareTargetSelector.SelectFromOtherGroups(
            [g1, g2, g3], "g1", @"C:\g1\app.log", CompareGroupMode.SameName, _detector);
        Assert.Equal(2, sameName.Count);
        Assert.Contains(@"C:\g2\APP.log", sameName);
        Assert.Contains(@"C:\g3\app.log", sameName);
        Assert.DoesNotContain(@"C:\g1\app.log", sameName);

        var sameType = CompareTargetSelector.SelectFromOtherGroups(
            [g1, g2, g3], "g1", @"C:\g1\app.log", CompareGroupMode.SameType, _detector);
        Assert.Equal(3, sameType.Count);
        Assert.Contains(@"C:\g2\APP.log", sameType);
        Assert.Contains(@"C:\g2\other.txt", sameType);
        Assert.Contains(@"C:\g3\app.log", sameType);
        Assert.DoesNotContain(@"C:\g1\app.log", sameType);
    }

    [Fact]
    public void ComputeAlignedTextDiff_IdenticalThreeFiles_ReportsNoDiffs()
    {
        var files = new[] { "a.txt", "b.txt", "c.txt" };
        var lines = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["a.txt"] = ["line1", "line2", "line3"],
            ["b.txt"] = ["line1", "line2", "line3"],
            ["c.txt"] = ["line1", "line2", "line3"]
        };

        MultiTextDiffResult result = _multiService.ComputeAlignedTextDiff("a.txt", files, lines);

        Assert.True(result.AllIdentical);
        Assert.Equal(3, result.Rows.Count);
        Assert.Empty(result.HunkFirstRowIndices);
        Assert.All(result.Rows, r => Assert.False(r.HasAnyDiff));
    }

    [Fact]
    public void ComputeAlignedTextDiff_AlignsModifiedAndInsertedLinesAcrossThreeFiles()
    {
        var files = new[] { "base.txt", "v2.txt", "v3.txt" };
        var lines = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["base.txt"] = ["alpha", "beta", "gamma"],
            ["v2.txt"] = ["alpha", "BETA", "gamma", "delta"],
            ["v3.txt"] = ["alpha", "beta", "gamma"]
        };

        MultiTextDiffResult result = _multiService.ComputeAlignedTextDiff("base.txt", files, lines);

        Assert.False(result.AllIdentical);
        Assert.Equal("base.txt", result.BaselinePath);
        Assert.Equal(4, result.Rows.Count);

        Assert.True(result.Summaries[0].IsBaseline);
        Assert.Equal(1, result.Summaries[1].ModifiedCount);
        Assert.Equal(1, result.Summaries[1].AddedCount);
        Assert.True(result.Summaries[2].AreIdentical);

        Assert.Equal(DiffLineKind.Modified, result.Rows[1].Cells[1].Kind);
        Assert.Equal(DiffLineKind.Unchanged, result.Rows[1].Cells[2].Kind);
        Assert.Equal(DiffLineKind.Added, result.Rows[3].Cells[1].Kind);
        Assert.Equal("delta", result.Rows[3].Cells[1].Text);
        Assert.Equal(2, result.HunkFirstRowIndices.Count);
    }

    [Fact]
    public void ComputeAlignedTextDiff_RespectsOptionsAndReordersBaselineFirst()
    {
        var files = new[] { "first.txt", "target.txt", "third.txt" };
        var lines = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["first.txt"] = ["  hello   world"],
            ["target.txt"] = ["Hello World"],
            ["third.txt"] = ["HELLO world  "]
        };

        MultiTextDiffResult strict = _multiService.ComputeAlignedTextDiff(
            "target.txt", files, lines, new FileCompareOptions(false, false));
        Assert.False(strict.AllIdentical);
        Assert.Equal("target.txt", strict.FilePaths[0]);

        MultiTextDiffResult relaxed = _multiService.ComputeAlignedTextDiff(
            "target.txt", files, lines, new FileCompareOptions(IgnoreWhitespace: true, IgnoreCase: true));
        Assert.True(relaxed.AllIdentical);
    }

    [Fact]
    public async Task CompareBinaryMetadataAsync_DetectsIdenticalAndDifferentFiles()
    {
        string baseFile = Path.Combine(_tempDir, "base.bin");
        string sameFile = Path.Combine(_tempDir, "same.bin");
        string diffFile = Path.Combine(_tempDir, "diff.bin");

        await File.WriteAllBytesAsync(baseFile, [1, 2, 3, 4]);
        await File.WriteAllBytesAsync(sameFile, [1, 2, 3, 4]);
        await File.WriteAllBytesAsync(diffFile, [1, 2, 3, 9]);

        var entries = await _multiService.CompareBinaryMetadataAsync(
            baseFile,
            [baseFile, sameFile, diffFile],
            _detector);

        Assert.Equal(3, entries.Count);
        Assert.True(entries[0].IsBaseline);
        Assert.True(entries[1].AreBytesIdenticalToBaseline);
        Assert.False(entries[2].AreBytesIdenticalToBaseline);
    }
}
