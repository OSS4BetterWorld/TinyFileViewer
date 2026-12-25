# R0014 - User Request

## Raw Request
- update File compare viewer:
  - allow user toggle line wrap
  - show Line Compare Viewer panel (at screen's bottom) for selected line ( display each line in a row )

## Intent & Working Scope
- Ensure `FileCompareControl` supports toggling line wrap (`btn_compare_wrap`, `Alt+Z`) for both the diff list and the bottom Line Compare Viewer panel.
- Add a collapsible/resizable **Line Compare Viewer** panel at the bottom of `FileCompareControl` that displays the currently selected diff row with Left line in Row 1 and Right line in Row 2 (each line in its own full-width row for vertical character alignment or wrapped inspection).
