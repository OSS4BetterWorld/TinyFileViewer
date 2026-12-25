# TC_R0025: Column Visibility Toggle & Per-File Display Range (CSV, XLSX)

## Preconditions
- TinyFileViewer is built and running.
- Sample CSV and XLSX files with at least 6 columns and 20 rows are available.

## Scenarios

### Scenario 1: Toggle Column Visibility in CSV / XLSX
1. Open the sample CSV file.
2. Click **Columns ▾** on the toolbar.
   - **Expected**: Dropdown lists **Show All Columns**, **Hide All Columns**, and a checkable item for every column.
3. Uncheck two columns.
   - **Expected**: Those columns hide immediately; info badge updates to show `{visible}/{total} cols | 2 hidden`.
4. Right-click a cell in another column → **Hide Selected Column(s)**.
   - **Expected**: Column hides immediately.
5. Close and re-open the same CSV file (or restart app).
   - **Expected**: Previously hidden columns remain hidden for that file.
6. Repeat steps 1–5 on an XLSX file (with 2 sheets).
   - **Expected**: Column visibility is saved per file **and** per sheet.

### Scenario 2: Configure Display Range (Rows & Columns) per File
1. Open the sample CSV file.
2. Click **Range…** on the toolbar.
3. Enter Start Row `2`, End Row `10`, Start Column `2`, End Column `4`, and click **Apply**.
   - **Expected**: Only rows 2–10 and columns 2–4 display; info badge shows `Rows 2–10 | Cols 2–4`.
4. Close and re-open the file.
   - **Expected**: Display range `Rows 2–10 | Cols 2–4` is restored automatically.
5. Open a different CSV file.
   - **Expected**: The other file is unaffected (shows all rows/columns).
6. Click **Range…** → **Reset to All** → **Apply** on the first file.
   - **Expected**: Full dataset displays again and the range badge summary clears.
