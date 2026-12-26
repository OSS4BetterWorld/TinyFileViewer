# R0035 — Highlight DONE Checklist Items in Green

## Request
Use Green color to highlight "DONE" item in checklist.

## Changes
- Added semantic theme brushes to `DarkTheme.xaml` and `LightTheme.xaml`:
  - `ChecklistDoneBgBrush` (`#2622C55E` dark / `#2822C55E` light)
  - `ChecklistDoneBorderBrush` (`#4ADE80` dark / `#16A34A` light)
  - `ChecklistDoneFgBrush` (`#86EFAC` dark / `#166534` light)
- Updated `GroupChecklistPanelControl.xaml.cs` and `WorkspaceChecklistsDialog.xaml.cs` to apply the green background, border, foreground, and `sc_checklist_item_done` tag when `DoneStatus == true`.
- Updated `testcases/TC_R0034_Checklists/scenario.md` expected result.
