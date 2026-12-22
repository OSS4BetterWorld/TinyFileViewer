# Walkthrough — R0005: Workspace & Per-Workspace Pinned Groups

## Changes Made
1. **Domain (`Domain/AppDataModels.cs`)**:
   - Added `Workspace` class (`Id`, `Name`, `PinnedGroups`).
   - Added `Workspaces` and `ActiveWorkspaceId` to `AppDataState`.
2. **Application (`Application/Interfaces/CoreInterfaces.cs`)**:
   - Added `GetActiveWorkspace`, `SetActiveWorkspace`, `CreateWorkspace`, `RenameWorkspace`, and `DeleteWorkspace` to `IAppDataStore`.
   - Added workspace-scoped overloads for `CreatePinnedGroup`, `DeletePinnedGroup`, `RenamePinnedGroup`, `PinFileToGroup`, and `UnpinFileFromGroup`.
3. **Infrastructure (`Infrastructure/Persistence/JsonAppDataStore.cs`)**:
   - Implemented workspace CRUD, active workspace persistence, and per-workspace pinned group management.
   - Added automatic migration in `Load()` for legacy top-level `PinnedGroups` into `Default Workspace`.
4. **Presentation (`Presentation/Controls/DocumentCenterControl.xaml` & `.xaml.cs`)**:
   - Added the Workspace bar (`cmb_workspace_selector`, `txt_rename_workspace`, `btn_dc_new_workspace`, `btn_dc_rename_workspace`, `btn_dc_delete_workspace`) to `card_pinned_groups`.
   - Scoped group tabs, group actions, and pinned file rendering to the active workspace.
5. **Tests & Testcases**:
   - Updated `tests/TinyFileViewer.Tests/AppDataStoreTests.cs` and added workspace tests.
   - Added `testcases/TC008/scenario.md`.
