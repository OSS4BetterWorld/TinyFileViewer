# TC_R0024: Save Selected Columns / Rows to Clipboard or File (CSV, XLSX)

## Preconditions
- TinyFileViewer is built and running.
- Sample CSV file (with at least 4 columns and 5 rows) and sample XLSX file (with headers) are available.

## Scenarios

### Scenario 1: CSV — Copy Selected Rows & Columns to Clipboard
1. Open the sample CSV file.
2. Select one or more cells spanning 2 rows and 1 column (e.g., Row 1 Col B, Row 3 Col B).
3. Ensure **Include Headers** is checked.
4. Click **Save Selected ▾** → **Copy Selected Row(s) to Clipboard**.
   - **Expected**: Clipboard contains headers + full rows 1 and 3 (all visible columns) in CSV format.
5. Click **Save Selected ▾** → **Copy Selected Column(s) to Clipboard**.
   - **Expected**: Clipboard contains header + all visible rows for column B only.
6. Uncheck **Include Headers** and repeat step 5.
   - **Expected**: Header row is omitted from clipboard text.

### Scenario 2: CSV — Save Selected Rows / Columns to File (CSV / TSV / XLSX)
1. Apply a search filter (e.g., Include Only matching rows).
2. Select cells in two columns.
3. Right-click the grid → **Save Selected Column(s) to File…**.
4. Save as `.csv`, then repeat saving as `.xlsx`.
   - **Expected**: Saved files contain only the currently visible (filtered) rows for the selected columns, and the `.xlsx` file opens cleanly in Excel / TinyFileViewer.

### Scenario 3: XLSX — Copy Selected Cells / Rows / Columns to Clipboard
1. Open the sample XLSX file.
2. Select cells spanning multiple rows/columns.
3. Press **Ctrl+C** (or click **Copy Selected**).
   - **Expected**: Clipboard contains TSV of the selected cells (with headers when **Include Headers** is checked).
4. Click **Save Selected ▾** → **Copy Selected Row(s) to Clipboard** / **Copy Selected Column(s) to Clipboard**.
   - **Expected**: Clipboard contains full visible columns for selected rows / full visible rows for selected columns as TSV.

### Scenario 4: XLSX — Save Selected Rows / Columns to File
1. Select cells in desired rows or columns.
2. Click **Save Selected ▾** → **Save Selected Row(s) to File…** (or **Save Selected Column(s) to File…**).
3. Choose `.xlsx`, `.csv`, or `.tsv` in the Save dialog and confirm.
   - **Expected**: File is written to disk and status bar reports saved scope, row/column counts, and filename. Re-opening the saved `.xlsx` in TinyFileViewer displays the exact exported data.
