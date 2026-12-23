# Execution Plan - R0013

## Overview
Add support for sharing a `PinnedDocumentGroup` from a source workspace to one or more target workspaces, preserving group name, pinned file paths, and per-file highlight colors while assigning a fresh group ID in the target workspace so edits remain independent.

## Architecture & Design Decisions
1. **Persistence (`IAppDataStore` & `JsonAppDataStore`)**:
   - Add `PinnedDocumentGroup? SharePinnedGroup(string sourceWorkspaceId, string groupId, string targetWorkspaceId)`.
   - Validate source workspace, source group, and target workspace exist, and `sourceWorkspaceId != targetWorkspaceId`.
   - Clone `Name`, `FilePaths` (new list), and `FileHighlightColors` (new case-insensitive dictionary) into a new `PinnedDocumentGroup` with a new `Id`.
   - Persist via `Save()`.
2. **Presentation (`DocumentCenterControl`)**:
   - Add `btn_dc_share_group` ("Share Group") in the Pinned Document Groups header bar, enabled when `Workspaces.Count > 1` and `_activeGroupId` is valid.
   - Clicking `btn_dc_share_group` opens a themed `Popup` listing all other workspaces with checkboxes + "Share" / "Cancel" buttons (supporting sharing to one or multiple target workspaces at once).
   - Add a `Share to Workspace` submenu on each group tab's `ContextMenu` listing other workspaces for one-click sharing.
   - Emit clear status messages via `StatusChanged`.
3. **Testing**:
   - Add unit tests in `AppDataStoreTests.cs` covering sharing to another workspace, preserving paths & highlight colors, independence of source and target groups, persistence across reload, and guards (same workspace, missing workspace/group).
   - Add test scenario in `testcases/TC_R0013_SharePinnedGroup/scenario.md`.
