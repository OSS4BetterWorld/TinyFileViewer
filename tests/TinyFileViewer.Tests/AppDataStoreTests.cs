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

        Assert.Single(store.GetActiveWorkspace().PinnedGroups); // Default group

        var workGroup = store.CreatePinnedGroup("Work Docs");
        string docPath = Path.Combine(_tempDir, "notes.md");
        store.PinFileToGroup(workGroup.Id, docPath);
        store.PinFileToGroup(workGroup.Id, docPath); // duplicate ignored

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();

        var foundGroup = reloaded.GetActiveWorkspace().PinnedGroups.FirstOrDefault(g => g.Id == workGroup.Id);
        Assert.NotNull(foundGroup);
        Assert.Equal("Work Docs", foundGroup.Name);
        Assert.Single(foundGroup.FilePaths);

        reloaded.UnpinFileFromGroup(workGroup.Id, docPath);
        Assert.Empty(reloaded.GetActiveWorkspace().PinnedGroups.First(g => g.Id == workGroup.Id).FilePaths);

        reloaded.DeletePinnedGroup(workGroup.Id);
        Assert.DoesNotContain(reloaded.GetActiveWorkspace().PinnedGroups, g => g.Id == workGroup.Id);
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

        var renamed = reloaded.GetActiveWorkspace().PinnedGroups.FirstOrDefault(g => g.Id == group.Id);
        Assert.NotNull(renamed);
        Assert.Equal("Project Alpha", renamed.Name);

        reloaded.RenamePinnedGroup(group.Id, "   ");
        Assert.Equal("Project Alpha", reloaded.GetActiveWorkspace().PinnedGroups.First(g => g.Id == group.Id).Name);

        reloaded.RenamePinnedGroup("non-existent-id", "Ignored");
        Assert.Equal("Project Alpha", reloaded.GetActiveWorkspace().PinnedGroups.First(g => g.Id == group.Id).Name);
    }

    [Fact]
    public void Workspaces_CreateSwitchRenameDelete_PersistsAndIsolatesPinnedGroups()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();

        var defaultWs = store.GetActiveWorkspace();
        Assert.Single(store.State.Workspaces);
        Assert.Equal("Default Workspace", defaultWs.Name);

        // Cannot delete the last remaining workspace
        store.DeleteWorkspace(defaultWs.Id);
        Assert.Single(store.State.Workspaces);

        var wsAlpha = store.CreateWorkspace("  Alpha Project  ");
        Assert.Equal("Alpha Project", wsAlpha.Name);
        Assert.Equal(wsAlpha.Id, store.GetActiveWorkspace().Id);

        var alphaGroupA = store.CreatePinnedGroup(wsAlpha.Id, "Backend");
        var alphaGroupB = store.CreatePinnedGroup(wsAlpha.Id, "Frontend");
        string fileA = Path.Combine(_tempDir, "api.cs");
        string fileB = Path.Combine(_tempDir, "app.tsx");
        store.PinFileToGroup(wsAlpha.Id, alphaGroupA.Id, fileA);
        store.PinFileToGroup(wsAlpha.Id, alphaGroupB.Id, fileB);

        // Switch back to default workspace and verify isolation
        store.SetActiveWorkspace(defaultWs.Id);
        Assert.Equal(defaultWs.Id, store.GetActiveWorkspace().Id);
        Assert.Single(store.GetActiveWorkspace().PinnedGroups);

        store.RenameWorkspace(wsAlpha.Id, "Alpha v2");

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();

        Assert.Equal(2, reloaded.State.Workspaces.Count);
        Assert.Equal(defaultWs.Id, reloaded.GetActiveWorkspace().Id);

        var loadedAlpha = reloaded.State.Workspaces.First(w => w.Id == wsAlpha.Id);
        Assert.Equal("Alpha v2", loadedAlpha.Name);
        Assert.Equal(3, loadedAlpha.PinnedGroups.Count); // default + Backend + Frontend
        Assert.Contains(Path.GetFullPath(fileA), loadedAlpha.PinnedGroups.First(g => g.Id == alphaGroupA.Id).FilePaths);
        Assert.Contains(Path.GetFullPath(fileB), loadedAlpha.PinnedGroups.First(g => g.Id == alphaGroupB.Id).FilePaths);

        reloaded.DeleteWorkspace(wsAlpha.Id);
        Assert.Single(reloaded.State.Workspaces);
        Assert.Equal(defaultWs.Id, reloaded.GetActiveWorkspace().Id);
    }

    [Fact]
    public void Workspaces_Load_MigratesLegacyTopLevelPinnedGroups()
    {
        string legacyFile = Path.Combine(_tempDir, "legacy.md");
        string legacyJson = $$"""
        {
          "RecentDocuments": [],
          "PinnedGroups": [
            {
              "Id": "legacy-group-1",
              "Name": "Legacy Docs",
              "FilePaths": [{{System.Text.Json.JsonSerializer.Serialize(legacyFile)}}]
            },
            {
              "Id": "legacy-group-2",
              "Name": "Legacy Specs",
              "FilePaths": []
            }
          ]
        }
        """;
        File.WriteAllText(_storePath, legacyJson);

        var store = new JsonAppDataStore(_storePath);
        store.Load();

        Assert.Single(store.State.Workspaces);
        var ws = store.GetActiveWorkspace();
        Assert.Equal(2, ws.PinnedGroups.Count);
        Assert.Equal("Legacy Docs", ws.PinnedGroups[0].Name);
        Assert.Single(ws.PinnedGroups[0].FilePaths);
        Assert.Equal("Legacy Specs", ws.PinnedGroups[1].Name);
        Assert.Empty(store.State.PinnedGroups);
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
