# R0037 — Auto Switch to Columns Mode

## Request
Auto switch to Columns Mode when the list size > Checklist view height & checklist item's width is short.

## Changes
- Added `AutoSwitchToColumns` (default `true`) on `Checklist` and updated `IChecklistStore` / `JsonAppDataStore.Checklists.cs` / `ChecklistService.CloneChecklist`.
- Added pure, testable `ChecklistService.ShouldAutoSwitchToColumns(...)` and `ChecklistService.ResolveEffectiveViewMode(...)`.
- Updated `ChecklistLayoutBuilder.ResolveEffectiveViewMode(...)` to measure unconstrained item sizes (`DesiredSize.Width` & `DesiredSize.Height`) against the scroll viewer viewport height and available column width.
- Added `Auto` toggle button (`btn_gc_view_auto` / `btn_ws_cl_view_auto`) and `SizeChanged` dynamic re-layout (with mode-change guard to prevent unnecessary rebuilds) in `GroupChecklistPanelControl` and `WorkspaceChecklistsDialog`.
- Clicking `List` or `Cols` manually sets `AutoSwitchToColumns = false` so manual overrides persist; clicking `Auto` re-enables automatic switching.
- Added 2 unit tests in `tests/TinyFileViewer.Tests/ChecklistTests.cs` and updated `testcases/TC_R0034_Checklists/scenario.md`.
