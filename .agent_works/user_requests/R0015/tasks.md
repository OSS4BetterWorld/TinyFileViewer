# R0015 - Tasks

- [x] T001: Fix `WorkspacePickerControl.Refresh()` to use fresh `WorkspaceOption` items so ComboBox updates after create/rename.
- [x] T002: Add `IsPublic` and `SharedFromGroupId` to `PinnedDocumentGroup`, add `SharePinnedGroupToAll` to `IAppDataStore`/`JsonAppDataStore`, and copy public groups in `CreateWorkspace`.
- [x] T003: Update `DocumentCenterControl` Share dropdown (`ShowShareGroupPopup`) and context menu to support `Share All (Public)` and display `✓` check marks for shared groups/workspaces.
- [x] T004: Add unit tests in `AppDataStoreTests.cs`, add testcase `TC_R0015_WorkspaceAndSharePublic/scenario.md`, run `dotnet build` and `dotnet test`, and commit.
