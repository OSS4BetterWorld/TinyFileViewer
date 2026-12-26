# R0036 — Checklist View Modes (List & Columns)

## Request
Support 2 view modes for checklist:
- listview mode (like current)
- columns mode: split to multiple columns (default is 2) to display more items

## Changes
- Added `ChecklistViewMode` (`List = 0`, `Columns = 1`), `ViewMode`, and `ColumnCount` (default `2`, clamped `2..6`) to `Checklist`.
- Added `ChecklistService.ClampColumnCount`, preserved `ViewMode`/`ColumnCount` in `CloneChecklist` and `NormalizeChecklist`.
- Added `SetWorkspaceChecklistViewMode` and `SetGroupChecklistViewMode` to `IChecklistStore` / `JsonAppDataStore.Checklists.cs`.
- Added `ChecklistLayoutBuilder` to render items in single-column List mode or N-column equal-width Columns mode.
- Added `List` / `Cols` segmented buttons and column count selector (`2..6`, default `2`) to both `GroupChecklistPanelControl` and `WorkspaceChecklistsDialog`.
- Added unit test `ChecklistViewMode_DefaultsToListAndTwoColumns_AndPersistsWithClamping` and updated `testcases/TC_R0034_Checklists/scenario.md`.
