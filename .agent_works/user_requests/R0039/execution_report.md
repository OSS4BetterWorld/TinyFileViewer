# R0039 — Copy Checklists Between Workspaces & Pinned Groups

## Request
Allow user to copy Checklist from a Workspace/Pinned group to other Workspace/pinned group.

## Changes
- Added to `IChecklistStore` and `JsonAppDataStore.Checklists.cs`:
  - `CopyWorkspaceChecklistToWorkspace(...)`
  - `CopyWorkspaceChecklistToGroup(...)`
  - `CopyGroupChecklistToWorkspace(...)`
  - Shared `AddClonedChecklistToWorkspaceUnsafe(...)` (applies as default to all target workspace groups if it becomes the target workspace's first checklist).
  - Existing `CopyChecklistToGroup(...)` continues handling Group → Group (same or cross-workspace).
- Upgraded `CopyChecklistDialog` to support both `Workspace` and `PinnedGroup` targets with clear `Workspace:` / `Group:` prefixes and static target builders (`BuildTargetsForWorkspaceSource`, `BuildTargetsForGroupSource`).
- Added `Copy to...` button (`btn_ws_cl_copy`) in `WorkspaceChecklistsDialog` and updated `GroupChecklistPanelControl` to copy to either Workspaces or Pinned Groups.
- Added 2 unit tests in `ChecklistTests.cs` covering all 4 copy directions and updated `testcases/TC_R0034_Checklists/scenario.md`.
