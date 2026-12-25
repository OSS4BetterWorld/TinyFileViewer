# TC_R0026: Advanced CSV & XLSX Features

## Scenarios

1. **Highlight Column(s)** (CSV & XLSX):
   - Select cell(s) in a column, pick a highlight color, click **Highlight Col(s)** (or context menu).
   - Expected: Column header and non-cell-overridden cells highlight; highlight persists after reopening the file.
2. **Toggle Sheet Visible** (XLSX):
   - Open a multi-sheet XLSX file, click **Sheets ▾**, uncheck a sheet (or right-click tab → **Hide Sheet**).
   - Expected: Tab hides immediately and stays hidden on reopen; **Show All Sheets** restores it.
3. **Total Row Count on Status Bar**:
   - Open CSV or XLSX, apply search or range filter.
   - Expected: Bottom status bar displays `Total Rows: N | Showing: M rows × C cols`.
4. **Filter Rows by Cells (with Count column)**:
   - Right-click a column cell → **Filter Rows by Column Values (Count)…**.
   - Expected: Dialog displays distinct values with occurrence **Count** column, search box, checkboxes, Select/Clear All, and Apply/Remove Filter.
   - Right-click cell(s) → **Filter Rows by Selected Cell Value(s)** filters immediately.
5. **Auto Hide Empty Columns**:
   - Open a CSV/XLSX containing an empty column.
   - Expected: With **Hide Empty Cols** checked (default), empty column is hidden and badge notes `empty hidden`; unchecking shows it immediately.
6. **Exclude Columns / Sheets (Always Hide)**:
   - Right-click cell → **Exclude Selected Column(s) (Always Hide)** or sheet tab → **Exclude Sheet (Always Hide)**.
   - Expected: Excluded items remain hidden even after **Show All Columns** / **Show All Sheets**; restore them by clicking the `[Excluded]` item in **Columns ▾** / **Sheets ▾**.
7. **Delete Selected Columns / Sheets (Overwrite or Save as New File)**:
   - Right-click cell → **Delete Selected Column(s)…** (or sheet tab → **Delete Sheet…**).
   - Choose **Yes** to overwrite original or **No** to save as a new file.
   - Expected: Modified CSV/XLSX saves cleanly with all remaining columns/sheets intact; deleting the last column or last sheet is blocked safely.
