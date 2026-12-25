# TC017 — Compare All (Multi-File Compare) Line Wrap & Bottom Line Compare Viewer Panel

## Preconditions
- `TinyFileViewer` is launched with 3 or more text/code files open (or selected in Document Center).

## Steps & Expected Results
1. **Open Compare All View**:
   - Click `Compare All` to open `MultiFileCompareControl`.
2. **Select a Row to Show Line Compare Viewer Panel**:
   - Click any row in `lst_multi_compare_rows`.
   - **Expected**:
     - The bottom **Line Compare Viewer** panel (`panel_multi_line_compare`) appears at the bottom of the screen.
     - Each compared file's line is displayed in its own full-width row (`ic_multi_line_compare_rows`) with file name, line number, and diff-colored background.
3. **Toggle Line Wrap (`btn_multi_compare_wrap` / `Alt+Z`)**:
   - Click `Wrap` (`btn_multi_compare_wrap`) or press `Alt+Z`.
   - **Expected**:
     - Both the multi-column diff table and the bottom Line Compare Viewer rows wrap long lines cleanly.
     - Toggling `Wrap` off restores `NoWrap` + `CharacterEllipsis` and horizontal scrolling in `sv_multi_line_compare`.
4. **Toggle / Close Line Compare Viewer Panel**:
   - Click `×` (`btn_multi_line_compare_close`) or uncheck `Line Compare` (`btn_multi_compare_line_panel`).
   - **Expected**: The bottom panel hides; re-checking `Line Compare` restores it for the selected row.
