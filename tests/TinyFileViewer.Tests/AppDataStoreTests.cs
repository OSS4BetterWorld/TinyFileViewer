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
            HighlightedCells = [new CsvCellCoord(0, 1), new CsvCellCoord(3, 2)],
            HighlightedRowColors = new Dictionary<int, string> { [2] = "#F59E0B", [5] = "#10B981" },
            HighlightedCellColors = [new CsvColoredCell(0, 1, "#3B82F6"), new CsvColoredCell(3, 2, "#EF4444")]
        };

        store.SaveCsvHighlights(csvPath, data);

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();

        var loaded = reloaded.GetCsvHighlights(csvPath);
        Assert.Equal([2, 5], loaded.HighlightedRows);
        Assert.Contains(new CsvCellCoord(0, 1), loaded.HighlightedCells);
        Assert.Contains(new CsvCellCoord(3, 2), loaded.HighlightedCells);
        Assert.Equal("#F59E0B", loaded.HighlightedRowColors[2]);
        Assert.Equal("#10B981", loaded.HighlightedRowColors[5]);
        Assert.Contains(new CsvColoredCell(0, 1, "#3B82F6"), loaded.HighlightedCellColors);
        Assert.Contains(new CsvColoredCell(3, 2, "#EF4444"), loaded.HighlightedCellColors);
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
            HighlightedBlocks = [0, 3],
            HighlightedBlockColors = new Dictionary<int, string> { [0] = "#8B5CF6", [3] = "#06B6D4" }
        };

        store.SaveMarkdownHighlights(mdPath, data);

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();

        var loaded = reloaded.GetMarkdownHighlights(mdPath);
        Assert.Equal([1, 10, 42], loaded.HighlightedLines);
        Assert.Equal([0, 3], loaded.HighlightedBlocks);
        Assert.Equal("#8B5CF6", loaded.HighlightedBlockColors[0]);
        Assert.Equal("#06B6D4", loaded.HighlightedBlockColors[3]);
    }

    [Fact]
    public void PinnedFileHighlightColor_SetUpdateClearAndPersist_WorksPerGroupAndWorkspace()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();

        var defaultWs = store.GetActiveWorkspace();
        var groupA = store.CreatePinnedGroup(defaultWs.Id, "Docs A");
        var groupB = store.CreatePinnedGroup(defaultWs.Id, "Docs B");
        string sharedFile = Path.Combine(_tempDir, "spec.md");

        store.PinFileToGroup(defaultWs.Id, groupA.Id, sharedFile);
        store.PinFileToGroup(defaultWs.Id, groupB.Id, sharedFile);

        // Set shorthand hex in group A and full hex in group B
        store.SetPinnedFileHighlightColor(defaultWs.Id, groupA.Id, sharedFile, "#f50");
        store.SetPinnedFileHighlightColor(defaultWs.Id, groupB.Id, sharedFile, "#10b981");

        // Invalid hex should be ignored without overwriting valid color
        store.SetPinnedFileHighlightColor(defaultWs.Id, groupA.Id, sharedFile, "not-a-color");

        // Unpinned file in another workspace should not be highlighted
        var wsBeta = store.CreateWorkspace("Beta");
        var betaGroup = wsBeta.PinnedGroups[0];
        store.SetPinnedFileHighlightColor(wsBeta.Id, betaGroup.Id, sharedFile, "#3B82F6");

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();

        Assert.Equal("#FF5500", reloaded.GetPinnedFileHighlightColor(defaultWs.Id, groupA.Id, sharedFile));
        Assert.Equal("#10B981", reloaded.GetPinnedFileHighlightColor(defaultWs.Id, groupB.Id, sharedFile));
        Assert.Null(reloaded.GetPinnedFileHighlightColor(wsBeta.Id, betaGroup.Id, sharedFile));

        // Clear highlight in group A and verify group B remains intact
        reloaded.SetPinnedFileHighlightColor(defaultWs.Id, groupA.Id, sharedFile, null);
        Assert.Null(reloaded.GetPinnedFileHighlightColor(defaultWs.Id, groupA.Id, sharedFile));
        Assert.Equal("#10B981", reloaded.GetPinnedFileHighlightColor(defaultWs.Id, groupB.Id, sharedFile));
    }

    [Fact]
    public void PinnedFileHighlightColor_UnpinFile_RemovesStoredHighlightColor()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();

        var group = store.GetActiveWorkspace().PinnedGroups[0];
        string file = Path.Combine(_tempDir, "notes.txt");
        store.PinFileToGroup(group.Id, file);
        store.SetPinnedFileHighlightColor(group.Id, file, "#EF4444");
        Assert.Equal("#EF4444", store.GetPinnedFileHighlightColor(group.Id, file));

        store.UnpinFileFromGroup(group.Id, file);
        Assert.Null(store.GetPinnedFileHighlightColor(group.Id, file));

        // Re-pinning the same file starts clean with no stale highlight color
        store.PinFileToGroup(group.Id, file);
        Assert.Null(store.GetPinnedFileHighlightColor(group.Id, file));
    }

    [Theory]
    [InlineData("#f59e0b", "#F59E0B")]
    [InlineData("10b981", "#10B981")]
    [InlineData(" #abc ", "#AABBCC")]
    [InlineData("fff", "#FFFFFF")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("#12345", null)]
    [InlineData("#GGGGGG", null)]
    public void PinnedFileHighlightPalette_NormalizeHex_ValidatesAndNormalizes(string input, string? expected)
    {
        Assert.Equal(expected, PinnedFileHighlightPalette.NormalizeHex(input));
    }

    [Fact]
    public void GetFileHighlightColor_PrefersActiveGroupAndFallsBackToAnyPinnedGroup()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();

        var groupA = store.GetActiveWorkspace().PinnedGroups[0];
        var groupB = store.CreatePinnedGroup("Secondary");

        string filePath = Path.Combine(_tempDir, "report.xlsx");
        string unpinnedPath = Path.Combine(_tempDir, "other.txt");

        store.PinFileToGroup(groupA.Id, filePath);
        store.PinFileToGroup(groupB.Id, filePath);
        store.SetPinnedFileHighlightColor(groupA.Id, filePath, "#F59E0B");
        store.SetPinnedFileHighlightColor(groupB.Id, filePath, "#3B82F6");

        Assert.Equal("#F59E0B", store.GetFileHighlightColor(filePath, groupA.Id));
        Assert.Equal("#3B82F6", store.GetFileHighlightColor(filePath, groupB.Id));

        // Removing highlight from preferred group falls back to other pinned group
        store.SetPinnedFileHighlightColor(groupA.Id, filePath, null);
        Assert.Equal("#3B82F6", store.GetFileHighlightColor(filePath, groupA.Id));

        Assert.Null(store.GetFileHighlightColor(unpinnedPath, groupA.Id));
    }

    [Fact]
    public void XlsxHighlights_SaveAndReload_PersistsPerSheetRowsAndCells()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();

        string xlsxPath = Path.Combine(_tempDir, "budget.xlsx");
        var sheet1Data = new CsvHighlightData
        {
            HighlightedRows = [1],
            HighlightedCells = [new CsvCellCoord(2, 3)],
            HighlightedRowColors = new Dictionary<int, string> { [1] = "#F59E0B" },
            HighlightedCellColors = [new CsvColoredCell(2, 3, "#10B981")]
        };
        var sheet2Data = new CsvHighlightData
        {
            HighlightedRows = [4],
            HighlightedRowColors = new Dictionary<int, string> { [4] = "#3B82F6" }
        };

        store.SaveXlsxHighlights(xlsxPath, "Summary", sheet1Data);
        store.SaveXlsxHighlights(xlsxPath, "Details", sheet2Data);

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();

        var loadedSummary = reloaded.GetXlsxHighlights(xlsxPath, "Summary");
        Assert.Equal([1], loadedSummary.HighlightedRows);
        Assert.Equal("#F59E0B", loadedSummary.HighlightedRowColors[1]);
        Assert.Single(loadedSummary.HighlightedCellColors);
        Assert.Equal("#10B981", loadedSummary.HighlightedCellColors[0].ColorHex);

        var loadedDetails = reloaded.GetXlsxHighlights(xlsxPath, "Details");
        Assert.Equal([4], loadedDetails.HighlightedRows);
        Assert.Equal("#3B82F6", loadedDetails.HighlightedRowColors[4]);
    }

    [Fact]
    public void SharePinnedGroup_CopiesFilesAndHighlightsIndependentlyToTargetWorkspace()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();

        var sourceWs = store.GetActiveWorkspace();
        var targetWs = store.CreateWorkspace("Project Beta");
        var sourceGroup = store.CreatePinnedGroup(sourceWs.Id, "Specs");

        string docA = Path.Combine(_tempDir, "spec-a.md");
        string docB = Path.Combine(_tempDir, "spec-b.csv");
        store.PinFileToGroup(sourceWs.Id, sourceGroup.Id, docA);
        store.PinFileToGroup(sourceWs.Id, sourceGroup.Id, docB);
        store.SetPinnedFileHighlightColor(sourceWs.Id, sourceGroup.Id, docA, "#F59E0B");

        var shared = store.SharePinnedGroup(sourceWs.Id, sourceGroup.Id, targetWs.Id);
        Assert.NotNull(shared);
        Assert.NotEqual(sourceGroup.Id, shared.Id);
        Assert.Equal("Specs", shared.Name);
        Assert.Equal(2, shared.FilePaths.Count);
        Assert.Equal("#F59E0B", shared.FileHighlightColors[Path.GetFullPath(docA)]);

        // Mutating the shared group in target workspace does not affect the source group
        store.UnpinFileFromGroup(targetWs.Id, shared.Id, docA);
        store.RenamePinnedGroup(targetWs.Id, shared.Id, "Beta Specs");

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();

        var reloadedSourceGroup = reloaded.State.Workspaces
            .First(w => w.Id == sourceWs.Id)
            .PinnedGroups
            .First(g => g.Id == sourceGroup.Id);
        Assert.Equal("Specs", reloadedSourceGroup.Name);
        Assert.Equal(2, reloadedSourceGroup.FilePaths.Count);
        Assert.Equal("#F59E0B", reloaded.GetPinnedFileHighlightColor(sourceWs.Id, sourceGroup.Id, docA));

        var reloadedTargetGroup = reloaded.State.Workspaces
            .First(w => w.Id == targetWs.Id)
            .PinnedGroups
            .First(g => g.Id == shared.Id);
        Assert.Equal("Beta Specs", reloadedTargetGroup.Name);
        Assert.Single(reloadedTargetGroup.FilePaths);
        Assert.Equal(Path.GetFullPath(docB), reloadedTargetGroup.FilePaths[0]);
    }

    [Fact]
    public void SharePinnedGroup_SameWorkspaceOrMissingIds_ReturnsNull()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();

        var ws = store.GetActiveWorkspace();
        var group = ws.PinnedGroups[0];

        Assert.Null(store.SharePinnedGroup(ws.Id, group.Id, ws.Id));
        Assert.Null(store.SharePinnedGroup(ws.Id, "missing-group", "missing-ws"));
        Assert.Null(store.SharePinnedGroup("missing-ws", group.Id, ws.Id));
    }

    [Fact]
    public void SharePinnedGroup_CalledTwiceToSameTarget_UpdatesExistingSharedCopyWithoutDuplicate()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();

        var sourceWs = store.GetActiveWorkspace();
        var targetWs = store.CreateWorkspace("Target WS");
        var sourceGroup = store.CreatePinnedGroup(sourceWs.Id, "Docs");
        string docA = Path.Combine(_tempDir, "a.md");
        string docB = Path.Combine(_tempDir, "b.md");
        store.PinFileToGroup(sourceWs.Id, sourceGroup.Id, docA);

        var first = store.SharePinnedGroup(sourceWs.Id, sourceGroup.Id, targetWs.Id);
        Assert.NotNull(first);
        Assert.Equal(sourceGroup.Id, first.SharedFromGroupId);

        store.PinFileToGroup(sourceWs.Id, sourceGroup.Id, docB);
        var second = store.SharePinnedGroup(sourceWs.Id, sourceGroup.Id, targetWs.Id);
        Assert.NotNull(second);
        Assert.Equal(first.Id, second.Id);
        Assert.Equal(2, second.FilePaths.Count);
        Assert.Single(targetWs.PinnedGroups, g => g.SharedFromGroupId == sourceGroup.Id);
    }

    [Fact]
    public void SharePinnedGroupToAll_MarksPublicSharesToAllWorkspacesAndCopiesToNewWorkspaces()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();

        var sourceWs = store.GetActiveWorkspace();
        var ws2 = store.CreateWorkspace("Workspace 2");
        var ws3 = store.CreateWorkspace("Workspace 3");
        var sourceGroup = store.CreatePinnedGroup(sourceWs.Id, "Public Specs");
        string docA = Path.Combine(_tempDir, "public-a.md");
        store.PinFileToGroup(sourceWs.Id, sourceGroup.Id, docA);
        store.SetPinnedFileHighlightColor(sourceWs.Id, sourceGroup.Id, docA, "#10B981");

        int sharedCount = store.SharePinnedGroupToAll(sourceWs.Id, sourceGroup.Id);
        Assert.Equal(2, sharedCount);
        Assert.True(sourceGroup.IsPublic);

        Assert.Contains(ws2.PinnedGroups, g => g.SharedFromGroupId == sourceGroup.Id && g.Name == "Public Specs");
        Assert.Contains(ws3.PinnedGroups, g => g.SharedFromGroupId == sourceGroup.Id && g.Name == "Public Specs");

        // Creating a new workspace later should automatically receive public pinned groups
        var ws4 = store.CreateWorkspace("Workspace 4");
        var inherited = ws4.PinnedGroups.FirstOrDefault(g => g.SharedFromGroupId == sourceGroup.Id);
        Assert.NotNull(inherited);
        Assert.Equal("Public Specs", inherited.Name);
        Assert.Single(inherited.FilePaths);
        Assert.Equal("#10B981", inherited.FileHighlightColors[Path.GetFullPath(docA)]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void HighlightColorLookup_WithEmptyOrWhitespacePath_ReturnsNullWithoutThrowing(string emptyPath)
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();

        var ws = store.GetActiveWorkspace();
        var group = ws.PinnedGroups.First();

        Assert.Null(store.GetFileHighlightColor(emptyPath, group.Id));
        Assert.Null(store.GetPinnedFileHighlightColor(ws.Id, group.Id, emptyPath));
    }

    [Fact]
    public void SetPinnedGroupSortMode_PersistsAcrossReload()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();

        var group = store.CreatePinnedGroup("Sorted Group");
        store.SetPinnedGroupSortMode(group.Id, PinnedSortMode.TypeAsc);

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();

        var persisted = reloaded.GetActiveWorkspace().PinnedGroups.FirstOrDefault(g => g.Id == group.Id);
        Assert.NotNull(persisted);
        Assert.Equal(PinnedSortMode.TypeAsc, persisted.SortMode);
    }
}
