using System.IO;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Persistence;
using Xunit;

namespace TinyFileViewer.Tests;

public sealed class AppDataStoreTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _storePath;

    public AppDataStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TinyFileViewerTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _storePath = Path.Combine(_tempDir, "appdata.json");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void RecordRecentDocument_DeduplicatesAndPersists()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();

        string fileA = Path.Combine(_tempDir, "a.csv");
        string fileB = Path.Combine(_tempDir, "b.md");
        store.RecordRecentDocument(fileA, FileKind.Csv);
        store.RecordRecentDocument(fileB, FileKind.Markdown);
        store.RecordRecentDocument(fileA, FileKind.Csv);

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();

        Assert.Equal(2, reloaded.State.RecentDocuments.Count);
        Assert.Equal(Path.GetFullPath(fileA), reloaded.State.RecentDocuments[0].FilePath);
        Assert.Equal(FileKind.Csv, reloaded.State.RecentDocuments[0].Kind);
        Assert.Equal(Path.GetFullPath(fileB), reloaded.State.RecentDocuments[1].FilePath);
    }

    [Fact]
    public void PinnedGroups_CreatePinUnpinDelete_PersistsCorrectly()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();

        Assert.Single(store.State.PinnedGroups); // Default group

        var workGroup = store.CreatePinnedGroup("Work Docs");
        string docPath = Path.Combine(_tempDir, "notes.md");
        store.PinFileToGroup(workGroup.Id, docPath);
        store.PinFileToGroup(workGroup.Id, docPath); // duplicate ignored

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();

        var foundGroup = reloaded.State.PinnedGroups.FirstOrDefault(g => g.Id == workGroup.Id);
        Assert.NotNull(foundGroup);
        Assert.Equal("Work Docs", foundGroup.Name);
        Assert.Single(foundGroup.FilePaths);

        reloaded.UnpinFileFromGroup(workGroup.Id, docPath);
        Assert.Empty(reloaded.State.PinnedGroups.First(g => g.Id == workGroup.Id).FilePaths);

        reloaded.DeletePinnedGroup(workGroup.Id);
        Assert.DoesNotContain(reloaded.State.PinnedGroups, g => g.Id == workGroup.Id);
    }

    [Fact]
    public void PinnedGroups_Rename_PersistsTrimmedNameAndIgnoresWhitespace()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();

        var group = store.CreatePinnedGroup("Work Docs");
        store.RenamePinnedGroup(group.Id, "  Project Alpha  ");

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();

        var renamed = reloaded.State.PinnedGroups.FirstOrDefault(g => g.Id == group.Id);
        Assert.NotNull(renamed);
        Assert.Equal("Project Alpha", renamed.Name);

        reloaded.RenamePinnedGroup(group.Id, "   ");
        Assert.Equal("Project Alpha", reloaded.State.PinnedGroups.First(g => g.Id == group.Id).Name);

        reloaded.RenamePinnedGroup("non-existent-id", "Ignored");
        Assert.Equal("Project Alpha", reloaded.State.PinnedGroups.First(g => g.Id == group.Id).Name);
    }

    [Fact]
    public void CsvHighlights_SaveAndReload_PersistsRowsAndCells()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();

        string csvPath = Path.Combine(_tempDir, "data.csv");
        var data = new CsvHighlightData
        {
            HighlightedRows = [2, 5],
            HighlightedCells = [new CsvCellCoord(0, 1), new CsvCellCoord(3, 2)]
        };

        store.SaveCsvHighlights(csvPath, data);

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();

        var loaded = reloaded.GetCsvHighlights(csvPath);
        Assert.Equal([2, 5], loaded.HighlightedRows);
        Assert.Contains(new CsvCellCoord(0, 1), loaded.HighlightedCells);
        Assert.Contains(new CsvCellCoord(3, 2), loaded.HighlightedCells);
    }

    [Fact]
    public void MarkdownHighlights_SaveAndReload_PersistsLinesAndBlocks()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();

        string mdPath = Path.Combine(_tempDir, "readme.md");
        var data = new MarkdownHighlightData
        {
            HighlightedLines = [1, 10, 42],
            HighlightedBlocks = [0, 3]
        };

        store.SaveMarkdownHighlights(mdPath, data);

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();

        var loaded = reloaded.GetMarkdownHighlights(mdPath);
        Assert.Equal([1, 10, 42], loaded.HighlightedLines);
        Assert.Equal([0, 3], loaded.HighlightedBlocks);
    }
}
