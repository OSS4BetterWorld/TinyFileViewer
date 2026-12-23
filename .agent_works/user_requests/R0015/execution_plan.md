# R0015 - Execution Plan

## Task 1: Fix Workspace Dropdown Name Update (`WorkspacePickerControl`)
- Introduce a lightweight immutable `WorkspaceOption(string Id, string Name)` projection for `cmb_workspace_selector.ItemsSource` in `WorkspacePickerControl.Refresh()` so every refresh provides new item instances and forces WPF `ComboBox` (`SelectionBoxItem` and dropdown items) to display the updated workspace name immediately after creation/rename.
- Ensure `cmb_workspace_selector.SelectedValue = activeWorkspace.Id` selects the matching item cleanly.

## Task 2: Domain & Persistence Support for Public & Shared Pinned Groups
- Update `PinnedDocumentGroup` in `Domain/AppDataModels.cs`:
  - Add `bool IsPublic` (default `false`).
  - Add `string? SharedFromGroupId` (tracks source group ID on shared copies).
- Update `IAppDataStore` and `JsonAppDataStore`:
  - Update `SharePinnedGroup(sourceWorkspaceId, groupId, targetWorkspaceId)` to set `SharedFromGroupId = sourceGroup.Id` on newly created copies, and if target workspace already has a copy with `SharedFromGroupId == sourceGroup.Id`, update it (or avoid duplicate copies) and return it.
  - Add `SharePinnedGroupToAll(string sourceWorkspaceId, string groupId)` which sets `sourceGroup.IsPublic = true` and shares it to all other workspaces, persisting the state.
  - Update `CreateWorkspace(string name)` so any `IsPublic` pinned groups in existing workspaces are automatically copied into the newly created workspace (deduplicated by `SharedFromGroupId`).

## Task 3: UI Updates for Share Pinned Group (`DocumentCenterControl`)
- Enable `btn_dc_share_group` whenever `_activeGroupId is not null && groups.Count > 0` (so a group can be marked `Share All (Public)` even with a single workspace).
- Update `ShowShareGroupPopup`:
  - Add a `"Share All (Public)"` checkbox at the top (with a `✓` check mark badge if `group.IsPublic` is already true). Checking it checks all other workspace checkboxes; unchecking a workspace checkbox unchecks `"Share All (Public)"`.
  - For each target workspace row, check if `targetWs.PinnedGroups.Any(g => string.Equals(g.SharedFromGroupId, group.Id, StringComparison.Ordinal))` and display a `✓` check mark indicator next to already-shared workspaces.
  - On confirm (`Share`), if `"Share All (Public)"` is checked, call `_appData.SharePinnedGroupToAll(activeWorkspace.Id, group.Id)` (and `RenderGroupTabs()` to refresh any public badge/tooltip); otherwise call `ShareGroupToWorkspaces`.
- Update the group tab right-click `ContextMenu` (`Share to Workspace`) to include `Share All (Public)` (`IsChecked = group.IsPublic`) and show `IsChecked = true` for workspaces that already have the group shared.

## Task 4: Tests & Verification
- Add unit tests in `tests/TinyFileViewer.Tests/AppDataStoreTests.cs` for `SharePinnedGroup` (`SharedFromGroupId` & idempotency), `SharePinnedGroupToAll` (`IsPublic = true`, sharing to all workspaces), and `CreateWorkspace` inheriting public groups.
- Add/update testcase documentation in `testcases/TC_R0015_WorkspaceAndSharePublic/scenario.md`.
- Run `dotnet build` and `dotnet test` and verify all tests pass.
- Commit changes to git.
