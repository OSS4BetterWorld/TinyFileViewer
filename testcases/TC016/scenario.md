# TC016 — File Compare Line Wrap & Bottom Line Compare Viewer Panel

## Preconditions
- `TinyFileViewer` is launched.
- Open a File Compare tab (`Ctrl+D` or `Compare...`) with two text/code files that have differing long lines.

## Steps & Expected Results
1. **Select a Diff Line to Show Line Compare Viewer Panel**:
   - Click any row in the Side-by-Side (`lst_compare_side_by_side`) or Unified (`lst_compare_unified`) diff list.
   - **Expected**:
     - The bottom **Line Compare Viewer** panel (`panel_line_compare`) appears at the bottom of the screen.
     - The Left line is displayed in Row 1 (`txt_line_compare_left`) and the Right line is displayed in Row 2 (`txt_line_compare_right`), with line numbers (`LEFT L#`, `RIGHT L#`) and diff status metadata (`lbl_line_compare_meta`).
2. **Toggle Line Wrap (`btn_compare_wrap` / `Alt+Z`)**:
   - Click `Wrap` (`btn_compare_wrap`) or press `Alt+Z`.
   - **Expected**:
     - Both the main diff list and the bottom Line Compare Viewer rows wrap long lines cleanly.
     - Toggling `Wrap` off restores `NoWrap` so Left and Right rows align vertically column-by-column with horizontal scrolling in `sv_line_compare`.
3. **Toggle / Close Line Compare Viewer Panel**:
   - Click `×` (`btn_line_compare_close`) or uncheck `Line Compare` (`btn_compare_line_panel`).
   - **Expected**: The bottom panel hides; re-checking `Line Compare` restores it for the selected row.
