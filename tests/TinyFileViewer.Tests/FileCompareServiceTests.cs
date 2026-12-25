using System.IO;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Tests;

public class FileCompareServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly FileCompareService _service = new();

    public FileCompareServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TinyFileViewer_CompareTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void ComputeTextDiff_IdenticalLines_ReturnsNoDifferences()
    {
        string[] lines = ["alpha", "beta", "gamma"];

        TextDiffResult result = _service.ComputeTextDiff(lines, lines);

        Assert.True(result.AreIdentical);
        Assert.Equal(0, result.AddedCount);
        Assert.Equal(0, result.RemovedCount);
        Assert.Equal(0, result.ModifiedCount);
        Assert.Equal(3, result.UnchangedCount);
        Assert.Empty(result.Hunks);
    }

    [Fact]
    public void ComputeTextDiff_AddedRemovedAndModified_ComputesAccurateRowsAndHunks()
    {
        string[] left = ["line1", "old2", "line3", "removed4"];
        string[] right = ["line1", "new2", "line3", "addedA", "addedB"];

        TextDiffResult result = _service.ComputeTextDiff(left, right);

        Assert.False(result.AreIdentical);
        Assert.Equal(2, result.UnchangedCount); // line1, line3
        Assert.Equal(2, result.ModifiedCount);  // old2->new2, removed4->addedA
        Assert.Equal(1, result.AddedCount);     // addedB
        Assert.Equal(0, result.RemovedCount);
        Assert.Equal(2, result.Hunks.Count);
    }

    [Fact]
    public void ComputeTextDiff_IgnoreWhitespaceAndCase_TreatsNormalizedLinesAsEqual()
    {
        string[] left = ["  Hello   World  ", "FOO"];
        string[] right = ["hello world", "foo"];

        TextDiffResult strict = _service.ComputeTextDiff(left, right, new FileCompareOptions(false, false));
        Assert.False(strict.AreIdentical);

        TextDiffResult relaxed = _service.ComputeTextDiff(left, right, new FileCompareOptions(IgnoreWhitespace: true, IgnoreCase: true));
        Assert.True(relaxed.AreIdentical);
        Assert.Equal(2, relaxed.UnchangedCount);
    }

    [Fact]
    public void ComputeTextDiff_StartOffsetOnly_IgnoresPrefixBeforeStartOffset()
    {
        string[] left = ["2026-01-01 INFO  Hello world", "2026-01-01 WARN  Retry"];
        string[] right = ["2026-12-31 INFO  Hello world", "2026-12-31 WARN  Retry"];

        TextDiffResult fullDiff = _service.ComputeTextDiff(left, right);
        Assert.False(fullDiff.AreIdentical);

        TextDiffResult offsetDiff = _service.ComputeTextDiff(left, right, new FileCompareOptions(StartOffset: 11));
        Assert.True(offsetDiff.AreIdentical);
        Assert.Equal(2, offsetDiff.UnchangedCount);
        Assert.Equal(left[0], offsetDiff.Rows[0].LeftText);
        Assert.Equal(right[0], offsetDiff.Rows[0].RightText);
    }

    [Fact]
    public void ComputeTextDiff_EndOffsetOnly_IgnoresSuffixFromEndOffset()
    {
        string[] left = ["ABCD-1111", "WXYZ-2222"];
        string[] right = ["ABCD-9999", "WXYZ-0000"];

        TextDiffResult offsetDiff = _service.ComputeTextDiff(left, right, new FileCompareOptions(EndOffset: 4));
        Assert.True(offsetDiff.AreIdentical);
        Assert.Equal(2, offsetDiff.UnchangedCount);
    }

    [Fact]
    public void ComputeTextDiff_StartAndEndOffset_ComparesOnlySliceAndHandlesOutOfRange()
    {
        string[] left = ["00:01 [OK] payload-a", "short"];
        string[] right = ["99:59 [OK] payload-b", "x"];

        TextDiffResult sliceDiff = _service.ComputeTextDiff(
            left,
            right,
            new FileCompareOptions(StartOffset: 6, EndOffset: 10));

        Assert.True(sliceDiff.AreIdentical);
        Assert.Equal(2, sliceDiff.UnchangedCount);

        TextDiffResult invertedRange = _service.ComputeTextDiff(
            left,
            right,
            new FileCompareOptions(StartOffset: 10, EndOffset: 5));
        Assert.True(invertedRange.AreIdentical);
    }

    [Fact]
    public async Task CompareTextFilesAsync_ComparesFilesFromDisk()
    {
        string leftPath = Path.Combine(_tempDir, "left.txt");
        string rightPath = Path.Combine(_tempDir, "right.txt");
        await File.WriteAllLinesAsync(leftPath, ["a", "b", "c"]);
        await File.WriteAllLinesAsync(rightPath, ["a", "x", "c", "d"]);

        TextDiffResult result = await _service.CompareTextFilesAsync(leftPath, rightPath);

        Assert.False(result.AreIdentical);
        Assert.Equal(2, result.UnchangedCount);
        Assert.Equal(1, result.ModifiedCount);
        Assert.Equal(1, result.AddedCount);
    }

    [Fact]
    public async Task CompareBinaryMetadataAsync_DetectsIdenticalAndDifferentFiles()
    {
        string fileA = Path.Combine(_tempDir, "a.bin");
        string fileB = Path.Combine(_tempDir, "b.bin");
        string fileC = Path.Combine(_tempDir, "c.bin");

        await File.WriteAllBytesAsync(fileA, [1, 2, 3, 4]);
        await File.WriteAllBytesAsync(fileB, [1, 2, 3, 4]);
        await File.WriteAllBytesAsync(fileC, [1, 2, 3, 5]);

        BinaryCompareMetadata same = await _service.CompareBinaryMetadataAsync(fileA, fileB);
        Assert.True(same.AreBytesIdentical);
        Assert.Equal(same.LeftSha256, same.RightSha256);

        BinaryCompareMetadata diff = await _service.CompareBinaryMetadataAsync(fileA, fileC);
        Assert.False(diff.AreBytesIdentical);
        Assert.NotEqual(diff.LeftSha256, diff.RightSha256);
    }
}
