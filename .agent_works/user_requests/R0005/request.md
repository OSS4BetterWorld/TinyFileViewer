# Request R0005

## User Request
- add Workspace:
   - each Workspace can have multiple pinned Groups

## Intent & Working Scope
- **Domain (`Domain/AppDataModels.cs`)**:
  - Add `Workspace` entity (`Id`, `Name`, `List<PinnedDocumentGroup> PinnedGroups`).
  - Update `AppDataState` with `List<Workspace> Workspaces` and `string? ActiveWorkspaceId`, keeping `PinnedGroups` for backward-compatible JSON migration.
- **Application (`Application/Interfaces/CoreInterfaces.cs`)**:
  - Extend `IAppDataStore` with workspace management methods (`GetActiveWorkspace`, `SetActiveWorkspace`, `CreateWorkspace`, `RenameWorkspace`, `DeleteWorkspace`) and workspace-scoped pinned group overloads (`CreatePinnedGroup`, `DeletePinnedGroup`, `RenamePinnedGroup`, `PinFileToGroup`, `UnpinFileFromGroup`) while retaining active-workspace convenience methods.
- **Infrastructure (`Infrastructure/Persistence/JsonAppDataStore.cs`)**:
  - Implement workspace CRUD, active workspace persistence, and automatic migration of legacy top-level `PinnedGroups` into the default workspace on `Load()`.
  - Ensure at least one workspace exists and each workspace has at least one pinned group.
- **Presentation (`Presentation/Controls/DocumentCenterControl.xaml` & `.xaml.cs`)**:
  - Add Workspace bar in `card_pinned_groups` with `cmb_workspace_selector` (`sc_combo`), inline `txt_rename_workspace` (`sc_input`), `btn_dc_new_workspace`, `btn_dc_rename_workspace`, and `btn_dc_delete_workspace` (`sc_btn`).
  - Switching workspace updates the pinned group tabs and pinned files list for that workspace.
- **Tests & Testcases**:
  - Add unit tests in `tests/TinyFileViewer.Tests/AppDataStoreTests.cs` for workspace CRUD, per-workspace pinned groups isolation, active workspace persistence, and legacy `PinnedGroups` migration.
  - Add `./testcases/TC008/scenario.md`.
