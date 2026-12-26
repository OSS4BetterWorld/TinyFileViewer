# R0034 Execution Plan — Checklist Feature

## Architecture & Design Patterns
- **Clean Architecture** (consistent with `.agent_works/analysis/project_best_practices.md`):
  - Pure C# `Domain` models (`Checklist`, `ChecklistItem`) with zero WPF dependencies.
  - Pure C# `Application` interface (`IChecklistStore`) following Interface Segregation Principle (keeps `IAppDataStore` unchanged while `JsonAppDataStore` implements both) and `ChecklistService` (stateless domain service for cloning, default resolution, progress calculation, and default-to-group syncing).
  - Atomic JSON persistence in `Infrastructure/Persistence/JsonAppDataStore.cs` (temp file + atomic move), preserving backward compatibility with existing `appdata.json` files.
  - Reusable WPF `Presentation` controls (`WorkspaceChecklistsDialog`, `GroupChecklistPanelControl`) with unique `x:Name` IDs, `sc_*` style classes, and `DynamicResource` brushes for full Dark/Light theme support.
- **Template / Clone-with-Sync Pattern**:
  - Workspace checklists act as templates.
  - When a workspace's default checklist is created (first checklist), explicitly configured, changed, edited, or when a new Pinned Group is created, `ChecklistService` clones/syncs it into every Pinned Group using `SourceWorkspaceChecklistId` and `SourceItemId`.
  - Each Pinned Group maintains its own independent `DoneStatus` per item!
  - Updating a workspace default checklist's name/items updates linked copies in groups while preserving existing `DoneStatus` values.
  - Copying a checklist from one Pinned Group to another deep-clones it as an independent custom checklist (`SourceWorkspaceChecklistId = null`, optional `resetDoneStatus`).

## Risks & Edge Cases Handled
- Legacy `appdata.json` without `Checklists` / `DefaultChecklistId` loads cleanly (null-normalized to `[]` / `null`).
- Deleting the configured default checklist automatically falls back to the first remaining workspace checklist (or `null` if none remain).
- Deleting the last item in a checklist keeps the checklist itself intact.
- Duplicate checklist application is prevented via `SourceWorkspaceChecklistId` matching.
- Custom checklists on a group (`SourceWorkspaceChecklistId == null`) are never overwritten by workspace default sync.
- Workspace & Pinned Group `SharedGroups` serialization preserves `Checklists` cleanly.
