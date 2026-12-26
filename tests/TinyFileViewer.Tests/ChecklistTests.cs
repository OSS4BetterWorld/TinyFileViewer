using System.IO;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Persistence;
using Xunit;

namespace TinyFileViewer.Tests;

public sealed class ChecklistTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _storePath;

    public ChecklistTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TinyFileViewerChecklistTests_" + Guid.NewGuid().ToString("N"));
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
    public void ChecklistItem_DefaultDoneStatusIsFalse_AndProgressComputesAccurately()
    {
        var item = new ChecklistItem { Text = "Review diff" };
        Assert.False(item.DoneStatus);

        var checklist = new Checklist
        {
            Name = "Review",
            Items =
            [
                new ChecklistItem { Text = "A", DoneStatus = true },
                new ChecklistItem { Text = "B", DoneStatus = false },
                new ChecklistItem { Text = "C", DoneStatus = true }
            ]
        };

        var progress = ChecklistService.GetProgress(checklist);
        Assert.Equal(2, progress.DoneCount);
        Assert.Equal(3, progress.TotalCount);
        Assert.False(progress.IsComplete);
        Assert.Equal("2/3", progress.Summary);

        checklist.Items[1].DoneStatus = true;
        Assert.True(ChecklistService.GetProgress(checklist).IsComplete);
    }

    [Fact]
    public void WorkspaceChecklists_FirstChecklistIsDefault_AndAppliedToAllPinnedGroups()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();
        var ws = store.GetActiveWorkspace();
        var group1 = ws.PinnedGroups[0];
        var group2 = store.CreatePinnedGroup(ws.Id, "Group 2");

        var first = store.CreateWorkspaceChecklist(ws.Id, "QA Checks", ["Lint", "Run Tests"]);
        var second = store.CreateWorkspaceChecklist(ws.Id, "Release Checks", ["Tag Version"]);

        Assert.Equal(first.Id, store.GetWorkspaceDefaultChecklist(ws.Id)?.Id);

        // First checklist is applied to both groups; second is not applied until configured as default.
        var g1Checklists = store.GetGroupChecklists(ws.Id, group1.Id);
        var g2Checklists = store.GetGroupChecklists(ws.Id, group2.Id);
        Assert.Single(g1Checklists);
        Assert.Single(g2Checklists);
        Assert.Equal("QA Checks", g1Checklists[0].Name);
        Assert.Equal(first.Id, g1Checklists[0].SourceWorkspaceChecklistId);
        Assert.Equal(2, g1Checklists[0].Items.Count);
        Assert.All(g1Checklists[0].Items, i => Assert.False(i.DoneStatus));

        // Toggling DoneStatus in Group 1 does not affect Group 2.
        store.SetGroupChecklistItemDoneStatus(ws.Id, group1.Id, g1Checklists[0].Id, g1Checklists[0].Items[0].Id, true);

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();
        Assert.True(reloaded.GetGroupChecklists(ws.Id, group1.Id)[0].Items[0].DoneStatus);
        Assert.False(reloaded.GetGroupChecklists(ws.Id, group2.Id)[0].Items[0].DoneStatus);
        Assert.Equal(first.Id, reloaded.GetWorkspaceDefaultChecklist(ws.Id)?.Id);
        Assert.NotEqual(second.Id, reloaded.GetWorkspaceDefaultChecklist(ws.Id)?.Id);
    }

    [Fact]
    public void WorkspaceChecklists_ExplicitDefaultConfig_AppliesConfiguredChecklistAndPreservesExisting()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();
        var ws = store.GetActiveWorkspace();
        var group1 = ws.PinnedGroups[0];
        var group2 = store.CreatePinnedGroup(ws.Id, "Group 2");

        var clA = store.CreateWorkspaceChecklist(ws.Id, "Checklist A", ["Step 1"]);
        var clB = store.CreateWorkspaceChecklist(ws.Id, "Checklist B", ["Step X", "Step Y"]);

        store.SetWorkspaceDefaultChecklist(ws.Id, clB.Id);

        Assert.Equal(clB.Id, store.GetWorkspaceDefaultChecklist(ws.Id)?.Id);
        Assert.Equal(2, store.GetGroupChecklists(ws.Id, group1.Id).Count);
        Assert.Equal(2, store.GetGroupChecklists(ws.Id, group2.Id).Count);
        Assert.Contains(store.GetGroupChecklists(ws.Id, group1.Id), c => c.SourceWorkspaceChecklistId == clA.Id);
        Assert.Contains(store.GetGroupChecklists(ws.Id, group1.Id), c => c.SourceWorkspaceChecklistId == clB.Id);
        Assert.Contains(store.GetGroupChecklists(ws.Id, group2.Id), c => c.SourceWorkspaceChecklistId == clB.Id);

        // Reload confirms configured default persists.
        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();
        Assert.Equal(clB.Id, reloaded.GetWorkspaceDefaultChecklist(ws.Id)?.Id);
    }

    [Fact]
    public void WorkspaceChecklists_DeletingConfiguredDefault_FallsBackToFirstAndDetachesGroupCopies()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();
        var ws = store.GetActiveWorkspace();
        var group = ws.PinnedGroups[0];

        var cl1 = store.CreateWorkspaceChecklist(ws.Id, "First", ["One"]);
        var cl2 = store.CreateWorkspaceChecklist(ws.Id, "Second", ["Two"]);
        store.SetWorkspaceDefaultChecklist(ws.Id, cl2.Id);

        // Mark an item done in the group's copy of cl2 before deleting cl2.
        var groupCopyOfCl2 = store.GetGroupChecklists(ws.Id, group.Id).First(c => c.SourceWorkspaceChecklistId == cl2.Id);
        store.SetGroupChecklistItemDoneStatus(ws.Id, group.Id, groupCopyOfCl2.Id, groupCopyOfCl2.Items[0].Id, true);

        store.DeleteWorkspaceChecklist(ws.Id, cl2.Id);

        // Default falls back to first remaining checklist.
        Assert.Equal(cl1.Id, store.GetWorkspaceDefaultChecklist(ws.Id)?.Id);

        // Group keeps its checked copy of cl2, detached from the deleted workspace checklist.
        var detached = store.GetGroupChecklists(ws.Id, group.Id).FirstOrDefault(c => c.Id == groupCopyOfCl2.Id);
        Assert.NotNull(detached);
        Assert.Null(detached.SourceWorkspaceChecklistId);
        Assert.True(detached.Items[0].DoneStatus);
    }

    [Fact]
    public void WorkspaceChecklists_EditingDefaultChecklist_SyncsToLinkedGroupsAndPreservesDoneStatus()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();
        var ws = store.GetActiveWorkspace();
        var group = ws.PinnedGroups[0];

        var wsCl = store.CreateWorkspaceChecklist(ws.Id, "QA", ["Check A", "Check B"]);
        var groupCl = store.GetGroupChecklists(ws.Id, group.Id)[0];
        store.SetGroupChecklistItemDoneStatus(ws.Id, group.Id, groupCl.Id, groupCl.Items[0].Id, true);

        // Also add a group-specific custom item to the linked checklist.
        store.AddGroupChecklistItem(ws.Id, group.Id, groupCl.Id, "Custom Group Note");

        // Update the workspace default checklist: rename, edit item A, remove item B, add item C.
        store.RenameWorkspaceChecklist(ws.Id, wsCl.Id, "QA v2");
        store.UpdateWorkspaceChecklistItem(ws.Id, wsCl.Id, wsCl.Items[0].Id, text: "Check A Updated");
        store.RemoveWorkspaceChecklistItem(ws.Id, wsCl.Id, wsCl.Items[1].Id);
        store.AddWorkspaceChecklistItem(ws.Id, wsCl.Id, "Check C");

        var updatedGroupCl = store.GetGroupChecklists(ws.Id, group.Id)[0];
        Assert.Equal("QA v2", updatedGroupCl.Name);
        Assert.Equal(3, updatedGroupCl.Items.Count); // A Updated, C, Custom Group Note

        var itemA = updatedGroupCl.Items.First(i => i.Text == "Check A Updated");
        Assert.True(itemA.DoneStatus); // Preserved!

        var itemC = updatedGroupCl.Items.First(i => i.Text == "Check C");
        Assert.False(itemC.DoneStatus);

        Assert.Contains(updatedGroupCl.Items, i => i.Text == "Custom Group Note");
    }

    [Fact]
    public void WorkspaceChecklists_IsolatedPerWorkspace()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();
        var ws1 = store.GetActiveWorkspace();
        var ws2 = store.CreateWorkspace("Workspace 2");

        store.CreateWorkspaceChecklist(ws1.Id, "WS1 Checklist", ["Item 1"]);

        Assert.Single(store.GetWorkspaceChecklists(ws1.Id));
        Assert.Empty(store.GetWorkspaceChecklists(ws2.Id));
        Assert.Empty(store.GetGroupChecklists(ws2.Id, ws2.PinnedGroups[0].Id));
    }

    [Fact]
    public void PinnedGroup_CreateNewGroup_AutomaticallyReceivesWorkspaceDefaultChecklist()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();
        var ws = store.GetActiveWorkspace();

        var def = store.CreateWorkspaceChecklist(ws.Id, "Onboarding", ["Read README", "Verify Env"]);
        var newGroup = store.CreatePinnedGroup(ws.Id, "New Feature Group");

        var checklists = store.GetGroupChecklists(ws.Id, newGroup.Id);
        Assert.Single(checklists);
        Assert.Equal(def.Id, checklists[0].SourceWorkspaceChecklistId);
        Assert.Equal("Onboarding", checklists[0].Name);
        Assert.Equal(2, checklists[0].Items.Count);
    }

    [Fact]
    public void PinnedGroup_CustomChecklists_MultipleChecklistsPerGroup_AndFullCrud()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();
        var ws = store.GetActiveWorkspace();
        var group = ws.PinnedGroups[0];

        var c1 = store.CreateGroupChecklist(ws.Id, group.Id, "Custom 1", ["Task 1", "Task 2"]);
        var c2 = store.CreateGroupChecklist(ws.Id, group.Id, "Custom 2", ["Task X"]);

        Assert.Equal(2, store.GetGroupChecklists(ws.Id, group.Id).Count);

        store.RenameGroupChecklist(ws.Id, group.Id, c1.Id, "Custom 1 Renamed");
        var addedItem = store.AddGroupChecklistItem(ws.Id, group.Id, c1.Id, "Task 3");
        Assert.NotNull(addedItem);

        store.UpdateGroupChecklistItem(ws.Id, group.Id, c1.Id, c1.Items[0].Id, text: "Task 1 Edited", doneStatus: true);
        store.RemoveGroupChecklistItem(ws.Id, group.Id, c1.Id, c1.Items[1].Id);

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();
        var lists = reloaded.GetGroupChecklists(ws.Id, group.Id);
        Assert.Equal(2, lists.Count);

        var loaded1 = lists.First(c => c.Id == c1.Id);
        Assert.Equal("Custom 1 Renamed", loaded1.Name);
        Assert.Null(loaded1.SourceWorkspaceChecklistId);
        Assert.Equal(2, loaded1.Items.Count);
        Assert.Equal("Task 1 Edited", loaded1.Items[0].Text);
        Assert.True(loaded1.Items[0].DoneStatus);
        Assert.Equal("Task 3", loaded1.Items[1].Text);

        reloaded.DeleteGroupChecklist(ws.Id, group.Id, c2.Id);
        Assert.Single(reloaded.GetGroupChecklists(ws.Id, group.Id));
    }

    [Fact]
    public void PinnedGroup_CopyChecklist_PreservesOrResetsDoneStatus_AndDetachesFromSource()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();
        var ws = store.GetActiveWorkspace();
        var groupA = ws.PinnedGroups[0];
        var groupB = store.CreatePinnedGroup(ws.Id, "Group B");

        var source = store.CreateGroupChecklist(ws.Id, groupA.Id, "Deploy", ["Build", "Verify"]);
        store.SetGroupChecklistItemDoneStatus(ws.Id, groupA.Id, source.Id, source.Items[0].Id, true);

        // Copy preserving DoneStatus
        var copyKeep = store.CopyChecklistToGroup(ws.Id, groupA.Id, source.Id, ws.Id, groupB.Id, resetDoneStatus: false);
        Assert.NotNull(copyKeep);
        Assert.NotEqual(source.Id, copyKeep.Id);
        Assert.Null(copyKeep.SourceWorkspaceChecklistId);
        Assert.True(copyKeep.Items[0].DoneStatus);
        Assert.False(copyKeep.Items[1].DoneStatus);
        Assert.NotEqual(source.Items[0].Id, copyKeep.Items[0].Id);

        // Copy resetting DoneStatus
        var copyReset = store.CopyChecklistToGroup(ws.Id, groupA.Id, source.Id, ws.Id, groupB.Id, resetDoneStatus: true);
        Assert.NotNull(copyReset);
        Assert.All(copyReset.Items, i => Assert.False(i.DoneStatus));

        // Mutating copy does not affect source
        store.SetGroupChecklistItemDoneStatus(ws.Id, groupB.Id, copyKeep.Id, copyKeep.Items[1].Id, true);
        Assert.False(store.GetGroupChecklists(ws.Id, groupA.Id)[0].Items[1].DoneStatus);

        // Reload confirms both copies persisted on Group B
        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();
        Assert.Equal(2, reloaded.GetGroupChecklists(ws.Id, groupB.Id).Count);
    }

    [Fact]
    public void PinnedGroup_CopyChecklist_AcrossWorkspaces_WorksAndPersists()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();
        var ws1 = store.GetActiveWorkspace();
        var g1 = ws1.PinnedGroups[0];
        var ws2 = store.CreateWorkspace("Target WS");
        var g2 = ws2.PinnedGroups[0];

        var src = store.CreateGroupChecklist(ws1.Id, g1.Id, "Audit", ["Check logs"]);
        store.SetGroupChecklistItemDoneStatus(ws1.Id, g1.Id, src.Id, src.Items[0].Id, true);

        var copied = store.CopyChecklistToGroup(ws1.Id, g1.Id, src.Id, ws2.Id, g2.Id, resetDoneStatus: true);
        Assert.NotNull(copied);

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();
        var targetLists = reloaded.GetGroupChecklists(ws2.Id, g2.Id);
        Assert.Single(targetLists);
        Assert.Equal("Audit", targetLists[0].Name);
        Assert.False(targetLists[0].Items[0].DoneStatus);
    }

    [Fact]
    public void Persistence_LegacyAppDataWithoutChecklists_LoadsCleanly()
    {
        const string legacyJson = """
        {
          "Workspaces": [
            {
              "Id": "legacy-ws",
              "Name": "Legacy",
              "PinnedGroups": [
                {
                  "Id": "legacy-group",
                  "Name": "Docs",
                  "FilePaths": []
                }
              ]
            }
          ],
          "ActiveWorkspaceId": "legacy-ws"
        }
        """;
        File.WriteAllText(_storePath, legacyJson);

        var store = new JsonAppDataStore(_storePath);
        store.Load();

        var ws = store.GetActiveWorkspace();
        Assert.Empty(ws.Checklists);
        Assert.Null(ws.DefaultChecklistId);
        Assert.Empty(ws.PinnedGroups[0].Checklists);
    }

    [Fact]
    public void Persistence_SharedPinnedGroup_PreservesChecklistsAcrossReload()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();
        var ws1 = store.GetActiveWorkspace();
        var sharedGroup = store.CreatePinnedGroup(ws1.Id, "Shared Group");
        var ws2 = store.CreateWorkspace("WS2");

        store.SharePinnedGroup(ws1.Id, sharedGroup.Id, ws2.Id);
        var cl = store.CreateGroupChecklist(ws1.Id, sharedGroup.Id, "Shared Checklist", ["Verify"]);
        store.SetGroupChecklistItemDoneStatus(ws1.Id, sharedGroup.Id, cl.Id, cl.Items[0].Id, true);

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();

        var ws2Lists = reloaded.GetGroupChecklists(ws2.Id, sharedGroup.Id);
        Assert.Single(ws2Lists);
        Assert.Equal("Shared Checklist", ws2Lists[0].Name);
        Assert.True(ws2Lists[0].Items[0].DoneStatus);
    }

    [Fact]
    public void ChecklistViewMode_DefaultsToListAndTwoColumns_AndPersistsWithClamping()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();
        var ws = store.GetActiveWorkspace();
        var group1 = ws.PinnedGroups[0];
        var group2 = store.CreatePinnedGroup(ws.Id, "Group 2");

        var wsCl = store.CreateWorkspaceChecklist(ws.Id, "Release", ["A", "B", "C", "D"]);
        Assert.Equal(ChecklistViewMode.List, wsCl.ViewMode);
        Assert.Equal(2, wsCl.ColumnCount);

        store.SetWorkspaceChecklistViewMode(ws.Id, wsCl.Id, ChecklistViewMode.Columns);
        Assert.Equal(ChecklistViewMode.Columns, store.GetWorkspaceChecklists(ws.Id)[0].ViewMode);
        Assert.Equal(2, store.GetWorkspaceChecklists(ws.Id)[0].ColumnCount);

        // Clamp out-of-range column counts
        store.SetWorkspaceChecklistViewMode(ws.Id, wsCl.Id, ChecklistViewMode.Columns, columnCount: 99);
        Assert.Equal(ChecklistService.MaxColumnCount, store.GetWorkspaceChecklists(ws.Id)[0].ColumnCount);

        store.SetWorkspaceChecklistViewMode(ws.Id, wsCl.Id, ChecklistViewMode.Columns, columnCount: 0);
        Assert.Equal(ChecklistService.DefaultColumnCount, store.GetWorkspaceChecklists(ws.Id)[0].ColumnCount);

        // Group checklist view mode is independent and copied cleanly
        var g1Cl = store.GetGroupChecklists(ws.Id, group1.Id)[0];
        store.SetGroupChecklistViewMode(ws.Id, group1.Id, g1Cl.Id, ChecklistViewMode.Columns, columnCount: 3);

        var copied = store.CopyChecklistToGroup(ws.Id, group1.Id, g1Cl.Id, ws.Id, group2.Id, resetDoneStatus: true);
        Assert.NotNull(copied);
        Assert.Equal(ChecklistViewMode.Columns, copied.ViewMode);
        Assert.Equal(3, copied.ColumnCount);

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();
        var reloadedG1Cl = reloaded.GetGroupChecklists(ws.Id, group1.Id)[0];
        Assert.Equal(ChecklistViewMode.Columns, reloadedG1Cl.ViewMode);
        Assert.Equal(3, reloadedG1Cl.ColumnCount);
        Assert.Equal(ChecklistViewMode.List, reloaded.GetGroupChecklists(ws.Id, group2.Id)[0].ViewMode);
    }

    [Fact]
    public void AutoSwitchToColumns_SwitchesOnlyWhenHeightOverflowsAndItemsAreShort()
    {
        // Overflows height (220 > 155) AND short items (180 <= (480 - 6) / 2 = 237) -> true
        Assert.True(ChecklistService.ShouldAutoSwitchToColumns(
            itemCount: 8,
            columnCount: 2,
            viewportWidth: 480,
            viewportHeight: 155,
            estimatedListHeight: 220,
            maxItemWidth: 180));

        // Does NOT overflow height (120 <= 155) -> false
        Assert.False(ChecklistService.ShouldAutoSwitchToColumns(
            itemCount: 4,
            columnCount: 2,
            viewportWidth: 480,
            viewportHeight: 155,
            estimatedListHeight: 120,
            maxItemWidth: 120));

        // Overflows height, but items are TOO WIDE (300 > 237) -> false
        Assert.False(ChecklistService.ShouldAutoSwitchToColumns(
            itemCount: 8,
            columnCount: 2,
            viewportWidth: 480,
            viewportHeight: 155,
            estimatedListHeight: 220,
            maxItemWidth: 300));

        // Narrow viewport (< 240) -> false
        Assert.False(ChecklistService.ShouldAutoSwitchToColumns(
            itemCount: 8,
            columnCount: 2,
            viewportWidth: 200,
            viewportHeight: 155,
            estimatedListHeight: 220,
            maxItemWidth: 80));

        // Single item -> false
        Assert.False(ChecklistService.ShouldAutoSwitchToColumns(
            itemCount: 1,
            columnCount: 2,
            viewportWidth: 500,
            viewportHeight: 20,
            estimatedListHeight: 40,
            maxItemWidth: 100));
    }

    [Fact]
    public void ResolveEffectiveViewMode_RespectsAutoFlagAndManualOverridePersistence()
    {
        var cl = new Checklist
        {
            Name = "Auto Test",
            ViewMode = ChecklistViewMode.List,
            ColumnCount = 2,
            AutoSwitchToColumns = true,
            Items = Enumerable.Range(1, 8).Select(i => new ChecklistItem { Text = $"Item {i}" }).ToList()
        };

        // Auto ON -> resolves to Columns when overflowing and short
        Assert.Equal(ChecklistViewMode.Columns, ChecklistService.ResolveEffectiveViewMode(cl, 480, 155, 220, 140));

        // Manual override to List (Auto OFF) -> stays List even when overflowing and short
        cl.AutoSwitchToColumns = false;
        cl.ViewMode = ChecklistViewMode.List;
        Assert.Equal(ChecklistViewMode.List, ChecklistService.ResolveEffectiveViewMode(cl, 480, 155, 220, 140));

        // Persistence check
        var store = new JsonAppDataStore(_storePath);
        store.Load();
        var ws = store.GetActiveWorkspace();
        var group = ws.PinnedGroups[0];
        var created = store.CreateGroupChecklist(ws.Id, group.Id, "Auto Checklist", ["1", "2"]);
        Assert.True(created.AutoSwitchToColumns);

        store.SetGroupChecklistViewMode(ws.Id, group.Id, created.Id, ChecklistViewMode.List, autoSwitchToColumns: false);

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();
        var loaded = reloaded.GetGroupChecklists(ws.Id, group.Id)[0];
        Assert.False(loaded.AutoSwitchToColumns);
        Assert.Equal(ChecklistViewMode.List, loaded.ViewMode);
    }

    [Fact]
    public void CopyChecklist_WorkspaceToWorkspace_AndAppliesDefaultWhenTargetEmpty()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();
        var ws1 = store.GetActiveWorkspace();
        var ws2 = store.CreateWorkspace("WS2");
        var ws2Group2 = store.CreatePinnedGroup(ws2.Id, "WS2 Group 2");

        var src = store.CreateWorkspaceChecklist(ws1.Id, "Standard QA", ["Lint", "Test"]);
        store.UpdateWorkspaceChecklistItem(ws1.Id, src.Id, src.Items[0].Id, doneStatus: true);
        store.SetWorkspaceChecklistViewMode(ws1.Id, src.Id, ChecklistViewMode.Columns, columnCount: 3, autoSwitchToColumns: false);

        var copied = store.CopyWorkspaceChecklistToWorkspace(ws1.Id, src.Id, ws2.Id, resetDoneStatus: false);
        Assert.NotNull(copied);
        Assert.NotEqual(src.Id, copied.Id);
        Assert.True(copied.Items[0].DoneStatus);
        Assert.Equal(ChecklistViewMode.Columns, copied.ViewMode);
        Assert.Equal(3, copied.ColumnCount);
        Assert.False(copied.AutoSwitchToColumns);

        // Since it was ws2's first checklist, it becomes ws2's default and applies to all groups in ws2.
        Assert.Equal(copied.Id, store.GetWorkspaceDefaultChecklist(ws2.Id)?.Id);
        Assert.Single(store.GetGroupChecklists(ws2.Id, ws2.PinnedGroups[0].Id));
        Assert.Single(store.GetGroupChecklists(ws2.Id, ws2Group2.Id));

        var copiedReset = store.CopyWorkspaceChecklistToWorkspace(ws1.Id, src.Id, ws2.Id, resetDoneStatus: true);
        Assert.NotNull(copiedReset);
        Assert.All(copiedReset.Items, i => Assert.False(i.DoneStatus));

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();
        Assert.Equal(2, reloaded.GetWorkspaceChecklists(ws2.Id).Count);
    }

    [Fact]
    public void CopyChecklist_WorkspaceToGroup_AndGroupToWorkspace_WorkIndependently()
    {
        var store = new JsonAppDataStore(_storePath);
        store.Load();
        var ws1 = store.GetActiveWorkspace();
        var ws1Group = ws1.PinnedGroups[0];
        var ws2 = store.CreateWorkspace("WS2");
        var ws2Group = ws2.PinnedGroups[0];

        var wsCl = store.CreateWorkspaceChecklist(ws1.Id, "Template", ["Check 1", "Check 2"]);
        store.UpdateWorkspaceChecklistItem(ws1.Id, wsCl.Id, wsCl.Items[0].Id, doneStatus: true);

        // Workspace -> Group (cross-workspace, independent custom copy)
        var groupCopy = store.CopyWorkspaceChecklistToGroup(ws1.Id, wsCl.Id, ws2.Id, ws2Group.Id, resetDoneStatus: true);
        Assert.NotNull(groupCopy);
        Assert.Null(groupCopy.SourceWorkspaceChecklistId);
        Assert.All(groupCopy.Items, i => Assert.False(i.DoneStatus));

        // Mutate group copy, then copy Group -> Workspace (promote to ws2)
        store.SetGroupChecklistItemDoneStatus(ws2.Id, ws2Group.Id, groupCopy.Id, groupCopy.Items[1].Id, true);
        var promoted = store.CopyGroupChecklistToWorkspace(ws2.Id, ws2Group.Id, groupCopy.Id, ws2.Id, resetDoneStatus: false);
        Assert.NotNull(promoted);
        Assert.False(promoted.Items[0].DoneStatus);
        Assert.True(promoted.Items[1].DoneStatus);

        // Also promote ws2 group checklist back into ws1 workspace
        var crossPromoted = store.CopyGroupChecklistToWorkspace(ws2.Id, ws2Group.Id, groupCopy.Id, ws1.Id, resetDoneStatus: true);
        Assert.NotNull(crossPromoted);
        Assert.All(crossPromoted.Items, i => Assert.False(i.DoneStatus));

        var reloaded = new JsonAppDataStore(_storePath);
        reloaded.Load();
        Assert.Equal(2, reloaded.GetWorkspaceChecklists(ws1.Id).Count);
        Assert.Single(reloaded.GetWorkspaceChecklists(ws2.Id));
        Assert.Contains(reloaded.GetGroupChecklists(ws2.Id, ws2Group.Id), c => c.Id == groupCopy.Id);
        Assert.Single(reloaded.GetGroupChecklists(ws1.Id, ws1Group.Id));
    }
}
