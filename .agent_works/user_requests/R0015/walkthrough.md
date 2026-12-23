# R0015 - Walkthrough

## Summary of Changes
1. **Workspace Dropdown Name Update (`Presentation/Controls/WorkspacePickerControl.xaml.cs`)**:
   - Projected `cmb_workspace_selector.ItemsSource` to fresh `WorkspaceOption(Id, Name)` records in `Refresh()` so WPF `ComboBox` (`SelectionBoxItem` and dropdown items) always refreshes immediately after creating and renaming a workspace.
2. **Share Pinned Group: Public & Check Marks**:
   - `Domain/AppDataModels.cs`: Added `IsPublic` (`bool`) and `SharedFromGroupId` (`string?`) to `PinnedDocumentGroup`.
   - `Application/Interfaces/CoreInterfaces.cs` & `Infrastructure/Persistence/JsonAppDataStore.cs`:
     - Added `SharePinnedGroupToAll(string sourceWorkspaceId, string groupId)` to mark `IsPublic = true` and share to all existing workspaces.
     - Updated `SharePinnedGroup(...)` to track `SharedFromGroupId` and update an existing shared copy instead of creating duplicates.
     - Updated `CreateWorkspace(...)` to automatically include any `IsPublic` pinned groups from existing workspaces.
   - `Presentation/Controls/DocumentCenterControl.xaml.cs`:
     - Updated `ShowShareGroupPopup` (Share dropdown) to include **Share All (Public)** (`chk_share_all_public`) and display `✓` check mark indicators next to already-shared workspaces and **Share All (Public)** when `IsPublic` is true.
     - Updated the group tab right-click `Share to Workspace` context menu to include **Share All (Public)** and `IsChecked` check marks for shared workspaces.
     - Enabled `btn_dc_share_group` whenever a pinned group is active so a group can be marked Public even with one workspace.
3. **Tests**:
   - Added unit tests in `tests/TinyFileViewer.Tests/AppDataStoreTests.cs` (`SharePinnedGroup_CalledTwiceToSameTarget_UpdatesExistingSharedCopyWithoutDuplicate` and `SharePinnedGroupToAll_MarksPublicSharesToAllWorkspacesAndCopiesToNewWorkspaces`).
   - Added `testcases/TC_R0015_WorkspaceAndSharePublic/scenario.md`.
