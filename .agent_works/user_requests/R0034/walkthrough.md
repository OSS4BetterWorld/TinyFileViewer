# R0034 Walkthrough — Checklist Feature

## What Was Built
1. **Domain Layer**
   - `Domain/ChecklistModels.cs`: `ChecklistItem` (`Id`, `Text`, `DoneStatus`, `SourceItemId`), `Checklist` (`Id`, `Name`, `Items`, `SourceWorkspaceChecklistId`), and `ChecklistProgress`.
   - `Domain/AppDataModels.cs`: Added `Checklists` + `DefaultChecklistId` to `Workspace`, and `Checklists` to `PinnedDocumentGroup`.
2. **Application Layer**
   - `Application/Interfaces/IChecklistStore.cs`: Dedicated interface (ISP) for workspace checklists, default checklist configuration/application, group checklists, and copying checklists across groups.
   - `Application/Services/ChecklistService.cs`: Pure domain helpers (`ResolveDefaultChecklist`, `IsDefaultChecklist`, `GetProgress`, `CloneChecklist`, `ApplyDefaultChecklistToGroup`, `ApplyDefaultChecklistToAllGroups`, `SyncLinkedChecklist`, `NormalizeChecklist`).
3. **Infrastructure Layer**
   - `Infrastructure/Persistence/JsonAppDataStore.Checklists.cs` (partial) + minimal hooks in `JsonAppDataStore.cs`:
     - Atomic JSON persistence of workspace and group checklists (backward compatible with legacy `appdata.json`).
     - First workspace checklist automatically acts as default and applies to all Pinned Groups in that workspace.
     - Explicit `SetWorkspaceDefaultChecklist` overrides the default and applies it to all Pinned Groups.
     - Editing the default checklist syncs name and item changes to linked group copies while preserving each group's `DoneStatus` and custom items.
     - Creating a new Pinned Group automatically applies the workspace's default checklist.
     - Deleting a workspace checklist detaches existing group copies (preserving checked progress) and falls back to the first remaining checklist.
     - `CopyChecklistToGroup` deep-clones a checklist independently to another Pinned Group (same or different workspace) with optional `resetDoneStatus`.
4. **Presentation Layer (Dark & Light Theme Aware, `x:Name` + `sc_*` Styles)**
   - `Presentation/Controls/WorkspaceChecklistsDialog.xaml(.cs)`: Manage Workspace checklists, define items, set default checklist, and apply/sync default to all groups.
   - `Presentation/Controls/GroupChecklistPanelControl.xaml(.cs)`: Collapsible panel embedded at the bottom of the Pinned Document Groups card in `DocumentCenterControl`, supporting multiple checklists per group, toggling `DoneStatus`, adding/removing items, renaming, deleting, and copying to another group.
   - `Presentation/Controls/CopyChecklistDialog.xaml(.cs)`: Select target Pinned Group (within active workspace or across workspaces) with optional `Reset DoneStatus to false on copy`.
   - `Presentation/Controls/DocumentCenterControl.xaml(.cs)`: Added `Checklists...` button in header, `Workspace Checklists...` menu item on group tabs, and integrated `GroupChecklistPanelControl`.
5. **Verification**
   - `tests/TinyFileViewer.Tests/ChecklistTests.cs`: 12 unit tests covering all requirements, sync preservation, copy behavior, legacy migration, and shared groups.
   - `testcases/TC_R0034_Checklists/scenario.md`: Manual UI verification scenarios.
   - `dotnet test`: **321 passed, 0 failed, 0 skipped**.
