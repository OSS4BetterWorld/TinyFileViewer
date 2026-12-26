# R0034 — Checklist Feature

## Raw Request
```
add Checklist feature:
- A Checklist is just a simple todo list with DoneStatus = true | false
- User can define Checklists for each Workspace.
- Workspace's default checklist is the first Checklist ( or user can config ), Workspace's default checklist will be apply for all Pinned Group in Workspace.
- User can create custom Checklist for a Pinned Group.
- User can copy Checklist from a Pinned Group to other Pinned Group.
- Each Pinned Group can have multiple Checklist
```

## Intent & Classification
- **Intent**: Feature addition (Workspace-level checklist templates, default checklist application to Pinned Groups, custom per-group checklists, copy checklists across groups, multiple checklists per group).
- **Scope**:
  - `Domain/`: `ChecklistModels.cs`, `AppDataModels.cs`
  - `Application/`: `Interfaces/IChecklistStore.cs`, `Services/ChecklistService.cs`
  - `Infrastructure/`: `Persistence/JsonAppDataStore.cs`
  - `Presentation/`:
    - `Controls/WorkspaceChecklistsDialog.xaml(.cs)` — manage Workspace Checklists & Default Checklist config & Apply to All Groups
    - `Controls/GroupChecklistPanelControl.xaml(.cs)` — reusable collapsible/compact checklist panel embedded inside Document Center's Pinned Document Groups card (supports multiple checklists per group, check/uncheck `DoneStatus`, add/rename/delete checklist, add/edit/delete todo items, copy checklist to another Pinned Group)
    - `Controls/DocumentCenterControl.xaml(.cs)` — integrate `Workspace Checklists` button and `GroupChecklistPanelControl`
  - `tests/TinyFileViewer.Tests/`: `ChecklistServiceTests.cs` + `ChecklistStoreTests.cs` (covering all rules and persistence/reload/edge cases)
  - `testcases/TC_R0034_Checklists/scenario.md`
