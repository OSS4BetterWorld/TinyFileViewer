# Execution Report — R0023

## Summary
Added Include Only / Exclude Only search filtering across Text, CSV, and XLSX viewers.

## Changes
- **Domain**:
  - `Domain/TextSearchModels.cs`: Added `SearchFilterMode` (`All`, `IncludeOnly`, `ExcludeOnly`), `TabularFilterTarget` (`Rows`, `Columns`), and `TabularFilterResult`.
- **Application**:
  - `Application/Services/TextSearchService.cs`: Added `GetFilteredLineNumbers(...)`.
  - `Application/Services/TabularFilterService.cs`: Added shared row/column Include/Exclude filtering engine (matching headers and cell values for column filtering).
- **Presentation**:
  - `Presentation/Virtualization/VirtualizingTextLineList.cs`: Added optional filtered line number mapping (`IndexOfLineNumber`) while preserving 1-based line numbers.
  - `Presentation/Virtualization/VirtualizingCsvRowList.cs`: Added optional filtered row index mapping (`IndexOfRowIndex`) while preserving original `RowIndex` and `RowNumber`.
  - `Presentation/Controls/TextFileViewerControl.xaml` & `.xaml.cs`: Added `cmb_text_search_filter_mode` (`All Lines`, `Include Only`, `Exclude Only`), updated search/navigation/go-to-line/badge behavior.
  - `Presentation/Controls/CsvViewerControl.xaml` & `.xaml.cs`: Added search bar (`txt_csv_search`, `chk_csv_match_case`, `cmb_csv_search_filter_mode`, `cmb_csv_search_filter_target`, `btn_csv_search_clear`), row filtering via `VirtualizingCsvRowList`, column filtering via `DataGridColumn.Visibility`, and updated info badge.
  - `Presentation/Controls/XlsxViewerControl.xaml` & `.xaml.cs`: Enhanced existing filter bar with `chk_xlsx_match_case`, `cmb_xlsx_search_filter_mode`, `cmb_xlsx_search_filter_target`, `btn_xlsx_search_clear`, wired to `TabularFilterService`.
- **Tests & Testcase Docs**:
  - `tests/TinyFileViewer.Tests/TextSearchServiceTests.cs`: Added filter and virtualized filtered list tests.
  - `tests/TinyFileViewer.Tests/TabularFilterServiceTests.cs`: Added row/column Include/Exclude, header matching, case sensitivity, and `VirtualizingCsvRowList` tests.
  - `testcases/TC_R0023_SearchIncludeExclude/scenario.md`: Added manual test scenarios.

## Verification
- `dotnet test tests/TinyFileViewer.Tests/TinyFileViewer.Tests.csproj --no-restore`
- Result: **Passed: 184, Failed: 0, Skipped: 0** (Duration: 1 s)
