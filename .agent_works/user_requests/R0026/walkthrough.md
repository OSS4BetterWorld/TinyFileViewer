# R0026 Walkthrough: Advanced CSV & XLSX Features

## Implemented Features

1. **Highlight Column(s)** (CSV & XLSX):
   - Extended `CsvHighlightData` in [AppDataModels.cs](file:///d:/DEV/vibelab/TinyFileViewer/Domain/AppDataModels.cs) and [JsonAppDataStore.cs](file:///d:/DEV/vibelab/TinyFileViewer/Infrastructure/Persistence/JsonAppDataStore.cs) with `HighlightedColumns` & `HighlightedColumnColors`.
   - Added **Highlight Col(s)** button and context menu action; highlights both column headers and cells (priority: cell > row > column).

2. **Toggle Sheet Visible (XLSX)**:
   - Added **Sheets ▾** toolbar dropdown (`btn_xlsx_sheets`) and sheet-tab context menu (`Hide Sheet`, `Exclude Sheet`, `Delete Sheet…`), persisted under workbook-level `TabularViewConfig` (`sheetName = ""`).

3. **Total Row Count on Status Bar (Bottom)**:
   - Both viewers now report `Total Rows: {total:N0} | Showing: {visible:N0} rows × {visibleCols}/{totalCols} cols` through `StatusChanged` → `lbl_status_message`.

4. **Filter Rows by Cells (with Count Column)**:
   - Added [TabularCellValueFilterService.cs](file:///d:/DEV/vibelab/TinyFileViewer/Application/Services/TabularCellValueFilterService.cs) and [TabularValueFilterDialog.xaml](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/TabularValueFilterDialog.xaml) / [`.xaml.cs`](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/TabularValueFilterDialog.xaml.cs) with distinct values, occurrence **Count** column, search box, checkboxes, Select/Clear All, and Remove Filter.
   - Added **Filter Rows by Selected Cell Value(s)**, **Filter Rows by Column Values (Count)…**, and **Clear Cell Value Filter** to both grids' context menus.

5. **Auto Hide Empty Columns (Toggleable)**:
   - Added `FindEmptyColumns` in [TabularDisplayRangeService.cs](file:///d:/DEV/vibelab/TinyFileViewer/Application/Services/TabularDisplayRangeService.cs) and `Hide Empty Cols` checkbox (`chk_csv_hide_empty_cols`, `chk_xlsx_hide_empty_cols`), persisted on `TabularViewConfig.AutoHideEmptyColumns` (default `true`).

6. **Exclude Columns / Sheets per File (Always Hide)**:
   - Added `ExcludedColumns`, `HiddenSheets`, and `ExcludedSheets` to `TabularViewConfig`.
   - Excluded items remain hidden even after **Show All Columns** / **Show All Sheets** and can be restored from the `[Excluded]` entries inside **Columns ▾** / **Sheets ▾**.

7. **Delete Selected Columns / Sheets (Overwrite or Save as New File)**:
   - Added [TabularFileMutationService.cs](file:///d:/DEV/vibelab/TinyFileViewer/Application/Services/TabularFileMutationService.cs), multi-sheet `XlsxWorkbookWriter.WriteWorkbook(...)` in [XlsxWorkbookWriter.cs](file:///d:/DEV/vibelab/TinyFileViewer/Infrastructure/Files/XlsxWorkbookWriter.cs), and [TabularDeleteSaveHelper.cs](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/TabularDeleteSaveHelper.cs).
   - Guards against deleting the last remaining column or sheet.
   - Overwriting reloads the CSV (via `FileSaved`) or XLSX workbook in-place.

## Verification
- Unit tests: [TabularR0026Tests.cs](file:///d:/DEV/vibelab/TinyFileViewer/tests/TinyFileViewer.Tests/TabularR0026Tests.cs)
- Manual UI scenario: [scenario.md](file:///d:/DEV/vibelab/TinyFileViewer/testcases/TC_R0026_TabularAdvanced/scenario.md)
- `dotnet test --filter "FullyQualifiedName~Tabular"`: **39 passed, 0 failed**.
