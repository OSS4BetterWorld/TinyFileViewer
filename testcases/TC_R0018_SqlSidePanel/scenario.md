# Test Case: TC_R0018_SqlSidePanel — Collapsible SQL Fields Side Panel

## Objective
Verify that opening a `.sql` file (or selecting SQL syntax) displays a collapsible right-side panel showing key-value pairs extracted from `SELECT`, `INSERT`, and `WHERE` clauses, supports filtering, jumping to lines, copying, and collapsing/expanding.

## Preconditions
- TinyFileViewer is running.
- A `.sql` file containing `SELECT` aliases/columns, `INSERT` values/assignments, and `WHERE` predicates is available.

## Steps & Expected Results
1. **Open `.sql` file**:
   - **Expected**: `TextFileViewerControl` opens with Syntax set to `SQL`, the `SQL Fields` toggle button (`btn_sql_panel_toggle`) is visible and checked, and the right-side panel (`panel_sql_side`) is expanded.
2. **Inspect SELECT, INSERT, and WHERE pairs**:
   - **Expected**: `SELECT (N)`, `INSERT (K)`, and `WHERE (M)` sections display extracted field keys and their values/expressions.
3. **Filter pairs**:
   - Type a field name or value into `txt_sql_filter`.
   - **Expected**: Only matching pairs remain visible and the count badge (`lbl_sql_count`) updates accordingly.
4. **Jump to line**:
   - Click a key-value row in the side panel.
   - **Expected**: The main SQL viewer selects and scrolls to the corresponding line.
5. **Collapse & Expand**:
   - Click the `»` collapse button (`btn_sql_panel_collapse`) or uncheck `SQL Fields` (`btn_sql_panel_toggle`).
   - **Expected**: The right-side panel collapses (`Width = 0`) and `btn_sql_panel_toggle` becomes unchecked. Clicking `SQL Fields` again restores the panel.
6. **Switch syntax to non-SQL**:
   - Change `cmb_syntax_lang` from `SQL` to `Plain Text`.
   - **Expected**: Both `btn_sql_panel_toggle` and `panel_sql_side` are hidden.
