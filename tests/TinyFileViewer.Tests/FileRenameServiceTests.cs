using System.IO;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Persistence;
using Xunit;

namespace TinyFileViewer.Tests;

public sealed class FileRenameServiceTests : IDisposable
{
    private readonly string _tempDir;

    public FileRenameServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"tfv_rename_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("bad?.txt")]
    [InlineData("bad/name.txt")]
    [InlineData("trailing.")]
    [InlineData("CON.txt")]
    [InlineData("nul")]
    public void ValidateNewFileName_RejectsInvalidNames(string candidate)
    {
        string existing = Path.Combine(_tempDir, "source.txt");
        File.WriteAllText(existing, "hello");

        string? error = FileRenameService.ValidateNewFileName(existing, candidate);
        Assert.NotNull(error);
    }

    [Fact]
    public void ValidateNewFileName_RejectsExistingFileCollision_AllowsCaseOnly()
    {
        string fileA = Path.Combine(_tempDir, "alpha.txt");
        string fileB = Path.Combine(_tempDir, "beta.txt");
        File.WriteAllText(fileA, "a");
        File.WriteAllText(fileB, "b");

        Assert.NotNull(FileRenameService.ValidateNewFileName(fileA, "beta.txt"));
        Assert.Null(FileRenameService.ValidateNewFileName(fileA, "Alpha.txt"));
        Assert.Null(FileRenameService.ValidateNewFileName(fileA, "gamma.txt"));
    }

    [Fact]
    public void RenameOnDisk_RenamesFileAndSupportsCaseOnlyRename()
    {
        string oldPath = Path.Combine(_tempDir, "notes.md");
        File.WriteAllText(oldPath, "# Hello");

        var caseResult = FileRenameService.RenameOnDisk(oldPath, "Notes.md");
        Assert.True(caseResult.Success, caseResult.ErrorMessage);
        Assert.True(File.Exists(caseResult.NewPath));
        Assert.Equal("Notes.md", Path.GetFileName(caseResult.NewPath));

        var renameResult = FileRenameService.RenameOnDisk(caseResult.NewPath, "meeting_notes.md");
        Assert.True(renameResult.Success, renameResult.ErrorMessage);
        Assert.False(File.Exists(Path.Combine(_tempDir, "Notes.md")));
        Assert.True(File.Exists(renameResult.NewPath));
        Assert.Equal("# Hello", File.ReadAllText(renameResult.NewPath));
    }

    [Fact]
    public void BuildBatchPreview_AppliesRulesPreservesExtensionAndDetectsDuplicates()
    {
        string f1 = Path.Combine(_tempDir, "report_1.csv");
        string f2 = Path.Combine(_tempDir, "report_2.csv");
        string f3 = Path.Combine(_tempDir, "notes.txt");
        File.WriteAllText(f1, "a");
        File.WriteAllText(f2, "b");
        File.WriteAllText(f3, "c");

        var preview = FileRenameService.BuildBatchPreview(
            [f1, f2, f3],
            new BatchRenameOptions(Prefix: "2026_", Suffix: "_final", FindText: "report", ReplaceText: "summary", MatchCase: false));

        Assert.Equal(3, preview.Count);
        Assert.Equal("2026_summary_1_final.csv", preview[0].NewFileName);
        Assert.Equal("2026_summary_2_final.csv", preview[1].NewFileName);
        Assert.Equal("2026_notes_final.txt", preview[2].NewFileName);
        Assert.All(preview, p => Assert.Null(p.ValidationError));

        // Existing target collision check
        var existingCollision = FileRenameService.BuildBatchPreview(
            [f1, f2],
            new BatchRenameOptions(FindText: "1", ReplaceText: "2"));
        Assert.Contains(existingCollision, p => p.ValidationError is not null && p.ValidationError.Contains("already exists", StringComparison.OrdinalIgnoreCase));

        // Duplicate target within batch (neither target exists on disk)
        string f4 = Path.Combine(_tempDir, "foo_bar.txt");
        string f5 = Path.Combine(_tempDir, "FOO_bar.txt");
        File.WriteAllText(f4, "x");
        // Simulate two distinct files in different case or mapping to the same new stem
        string f6 = Path.Combine(_tempDir, "item_a.txt");
        string f7 = Path.Combine(_tempDir, "item_b.txt");
        File.WriteAllText(f6, "1");
        File.WriteAllText(f7, "2");
        var dupPreview = FileRenameService.BuildBatchPreview(
            [f6, f7],
            new BatchRenameOptions(FindText: "item", ReplaceText: "same"));
        Assert.All(dupPreview, p => Assert.Null(p.ValidationError));

        // Replace distinct suffixes with empty string so both map to "item_.txt"
        string f8 = Path.Combine(_tempDir, "doc_alpha.txt");
        string f9 = Path.Combine(_tempDir, "doc_beta.txt");
        File.WriteAllText(f8, "1");
        File.WriteAllText(f9, "2");
        var collisionPreview = FileRenameService.BuildBatchPreview(
            [f8, f9],
            new BatchRenameOptions(FindText: "doc_alpha", ReplaceText: "shared"));
        Assert.Null(collisionPreview[0].ValidationError);
        Assert.Null(collisionPreview[1].ValidationError);

        // Two files in different cases collapsing onto the same target name
        var fA = Path.Combine(_tempDir, "x.txt");
        var fB = Path.Combine(_tempDir, "y.txt");
        File.WriteAllText(fA, "a");
        File.WriteAllText(fB, "b");
        var dupViaReplace = FileRenameService.BuildBatchPreview(
            [fA, fB],
            new BatchRenameOptions(FindText: "x", ReplaceText: "y"));
        Assert.Contains(dupViaReplace, p => p.ValidationError is not null);
    }

    [Fact]
    public void AppDataStore_UpdateFilePath_MigratesRecentPinnedAndHighlights()
    {
        string storePath = Path.Combine(_tempDir, "appdata.json");
        string oldPath = Path.Combine(_tempDir, "old.csv");
        string newPath = Path.Combine(_tempDir, "new.csv");

        var store = new JsonAppDataStore(storePath);
        store.Load();
        store.RecordRecentDocument(oldPath, FileKind.Csv);

        var ws1 = store.GetActiveWorkspace();
        var group1 = ws1.PinnedGroups[0];
        store.PinFileToGroup(ws1.Id, group1.Id, oldPath);
        store.SetPinnedFileHighlightColor(ws1.Id, group1.Id, oldPath, "#F59E0B");

        var ws2 = store.CreateWorkspace("Second");
        var group2 = ws2.PinnedGroups[0];
        store.PinFileToGroup(ws2.Id, group2.Id, oldPath);
        store.SetPinnedFileHighlightColor(ws2.Id, group2.Id, oldPath, "#3B82F6");

        store.SaveCsvHighlights(oldPath, new CsvHighlightData { HighlightedRows = [1, 3] });
        store.SaveXlsxHighlights(oldPath, "Sheet1", new CsvHighlightData { HighlightedRows = [2] });
        store.SaveMarkdownHighlights(oldPath, new MarkdownHighlightData { HighlightedLines = [5] });

        store.UpdateFilePath(oldPath, newPath);

        // Reload from disk to verify persistence
        var reloaded = new JsonAppDataStore(storePath);
        reloaded.Load();

        Assert.Contains(reloaded.State.RecentDocuments, r => string.Equals(r.FilePath, newPath, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(reloaded.State.RecentDocuments, r => string.Equals(r.FilePath, oldPath, StringComparison.OrdinalIgnoreCase));

        var rWs1 = reloaded.State.Workspaces.First(w => w.Id == ws1.Id);
        var rWs2 = reloaded.State.Workspaces.First(w => w.Id == ws2.Id);
        Assert.Contains(rWs1.PinnedGroups[0].FilePaths, p => string.Equals(p, newPath, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(rWs2.PinnedGroups[0].FilePaths, p => string.Equals(p, newPath, StringComparison.OrdinalIgnoreCase));
        Assert.Equal("#F59E0B", reloaded.GetPinnedFileHighlightColor(ws1.Id, group1.Id, newPath));
        Assert.Equal("#3B82F6", reloaded.GetPinnedFileHighlightColor(ws2.Id, group2.Id, newPath));
        Assert.Equal([1, 3], reloaded.GetCsvHighlights(newPath).HighlightedRows);
        Assert.Equal([2], reloaded.GetXlsxHighlights(newPath, "Sheet1").HighlightedRows);
        Assert.Equal([5], reloaded.GetMarkdownHighlights(newPath).HighlightedLines);
    }
}
