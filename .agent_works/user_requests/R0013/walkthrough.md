# Walkthrough - R0013: Share Pinned Group Between Workspaces

## Changes Made
1. **Persistence (`IAppDataStore` & `JsonAppDataStore`)**:
   - Added `SharePinnedGroup(string sourceWorkspaceId, string groupId, string targetWorkspaceId)` to `IAppDataStore` and implemented it in `JsonAppDataStore`.
   - Clones the source group's `Name`, `FilePaths`, and `FileHighlightColors` into a new `PinnedDocumentGroup` with a fresh `Id` in the target workspace, and persists state via `Save()`.
   - Guards against missing IDs or sharing to the same workspace (`sourceWorkspaceId == targetWorkspaceId`).
2. **UI (`DocumentCenterControl`)**:
   - Added `btn_dc_share_group` ("Share") in the Pinned Document Groups header bar, enabled when more than one workspace exists.
   - Clicking **Share** opens a themed popup allowing the user to select one or more target workspaces and share the active pinned group.
   - Added a **Share to Workspace** submenu to each pinned group tab's context menu for one-click sharing to any other workspace.
3. **Tests**:
   - Added `SharePinnedGroup_CopiesFilesAndHighlightsIndependentlyToTargetWorkspace` and `SharePinnedGroup_SameWorkspaceOrMissingIds_ReturnsNull` in `tests/TinyFileViewer.Tests/AppDataStoreTests.cs`.
   - Added test scenario `testcases/TC_R0013_SharePinnedGroup/scenario.md`.
