# Execution Plan — R0005

## 1. Domain & Application
- Add `Workspace` class to `Domain/AppDataModels.cs` with `Id`, `Name`, and `PinnedGroups`.
- Add `Workspaces` and `ActiveWorkspaceId` to `AppDataState`.
- Update `IAppDataStore` in `Application/Interfaces/CoreInterfaces.cs` with workspace operations and workspace-scoped pinned group operations.

## 2. Infrastructure
- Update `JsonAppDataStore` in `Infrastructure/Persistence/JsonAppDataStore.cs`:
  - `Load()` migrates any legacy `State.PinnedGroups` into a default `Workspace`, ensures at least one workspace exists, ensures every workspace has at least one `PinnedDocumentGroup`, and normalizes `ActiveWorkspaceId`.
  - Implement `GetActiveWorkspace`, `SetActiveWorkspace`, `CreateWorkspace`, `RenameWorkspace`, `DeleteWorkspace`.
  - Implement workspace-scoped `CreatePinnedGroup`, `DeletePinnedGroup`, `RenamePinnedGroup`, `PinFileToGroup`, `UnpinFileFromGroup`, with active-workspace overloads delegating to `GetActiveWorkspace().Id`.

## 3. Presentation
- Update `Presentation/Controls/DocumentCenterControl.xaml`:
  - Add a Workspace selector & action bar (`cmb_workspace_selector`, `txt_rename_workspace`, `btn_dc_new_workspace`, `btn_dc_rename_workspace`, `btn_dc_delete_workspace`) at the top of `card_pinned_groups`, using `sc_*` styles and IDs.
- Update `Presentation/Controls/DocumentCenterControl.xaml.cs`:
  - Bind/render workspaces, handle switching active workspace, creating a new workspace (entering inline rename), renaming inline (`Enter`/`Escape`/`LostKeyboardFocus`), and deleting workspace (disabled when only 1 workspace remains).
  - Scope group tabs, group actions, and pinned files to `_appData.GetActiveWorkspace()`.

## 4. Verification
- Update and add xUnit tests in `tests/TinyFileViewer.Tests/AppDataStoreTests.cs`.
- Add `testcases/TC008/scenario.md`.
- Run `dotnet test` and `dotnet build`.
- Record `execution_report.md`, `walkthrough.md`, and commit all changes.
