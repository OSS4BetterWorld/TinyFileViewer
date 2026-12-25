# TC_R0023: Search Include Only / Exclude Only

## Preconditions
- TinyFileViewer is built and running.
- Sample files available: a multi-line `.txt` file, a `.csv` file with headers and multiple rows/columns, and an `.xlsx` workbook.

## Scenario 1: Text File Search Filtering
1. Open a text file containing matching and non-matching lines (e.g., `INFO`, `WARN`, `ERROR`).
2. Enter `ERROR` in `txt_text_search`.
3. Select `Include Only` in `cmb_text_search_filter_mode`.
   - **Expected**: Only lines containing `ERROR` are displayed; original line numbers are preserved; badge displays `<matched>/<total> lines`.
4. Select `Exclude Only` in `cmb_text_search_filter_mode`.
   - **Expected**: Lines containing `ERROR` are hidden; all other lines remain displayed with original line numbers.
5. Toggle `chk_text_match_case` (`Aa`) and verify filtering respects case sensitivity.
6. Click `btn_text_search_clear` (or press `Esc`).
   - **Expected**: Search query clears, mode resets to `All Lines`, and all lines are restored.

## Scenario 2: CSV Row & Column Filtering
1. Open a CSV file (e.g., columns `Id,Name,Role,Email`).
2. Enter `Admin` in `txt_csv_search`, leave target as `Rows`, mode as `Include Only`.
   - **Expected**: Only rows containing `Admin` are displayed; original row numbers remain intact; badge shows `<visible>/<total> rows × <cols> cols`.
3. Change mode to `Exclude Only`.
   - **Expected**: Rows containing `Admin` are hidden.
4. Enter `Email` (or a value found only in one column), set target to `Columns`, mode to `Include Only`.
   - **Expected**: Only columns matching in their header or cells remain visible.
5. Change mode to `Exclude Only`.
   - **Expected**: Matching columns are hidden while non-matching columns remain visible.
6. Click `btn_csv_search_clear` (or press `Esc`).
   - **Expected**: All rows and columns are restored.

## Scenario 3: XLSX Row & Column Filtering
1. Open an XLSX workbook and repeat steps 2–6 of Scenario 2 using `txt_xlsx_search`, `chk_xlsx_match_case`, `cmb_xlsx_search_filter_mode`, `cmb_xlsx_search_filter_target`, and `btn_xlsx_search_clear`.
   - **Expected**: Matching rows or columns are included or excluded accurately per sheet, honoring `First row header` and `Aa` match case.
