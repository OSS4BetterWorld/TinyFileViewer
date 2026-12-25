# Request R0023: Update Search with Include/Exclude Filtering

## User Request
update search:
- in text file: add option to Include Only or Exclude Only lines with matched text
- in CSV, xlsx: add option to Include Only or Exclude Only rows/columns with matched text

## Scope
- **Domain**:
  - `Domain/TextSearchModels.cs`: Add `SearchFilterMode` enum (`All`, `IncludeOnly`, `ExcludeOnly`) and `TabularFilterTarget` enum (`Rows`, `Columns`, `RowsAndColumns` — or `Rows`, `Columns` for clear row/column filtering; let's support `Rows`, `Columns`, and `RowsAndColumns` or keep it clean: `Rows` and `Columns`!). Wait: "rows/columns" — let's think carefully:
    - Filter Mode dropdown: `All` (default, no filtering), `Include Only`, `Exclude Only`
    - Filter Target dropdown (CSV & XLSX): `Rows`, `Columns`
    - Having `Rows` and `Columns` (both clear and unambiguous) directly matches "Include Only or Exclude Only rows/columns with matched text".
- **Application**:
  - `Application/Services/TextSearchService.cs`:
    - Pure-C# helper `GetFilteredLineNumbers(ILineIndexedFileSource source, string? query, SearchFilterMode mode, StringComparison comparison)` returning filtered 1-based line numbers (or `null` when unfiltered / `All` mode or empty query).
  - `Application/Services/TabularFilterService.cs`:
    - Pure-C# helper for computing visible row indices and visible column indices for any tabular data source (CSV and XLSX) given headers, row count, row getter, query, `SearchFilterMode`, `TabularFilterTarget`, and `StringComparison`.
    - For **Rows**:
      - `IncludeOnly`: keep rows where any cell matches `query`.
      - `ExcludeOnly`: keep rows where no cell matches `query`.
      - Columns: all columns remain visible.
    - For **Columns**:
      - A column matches if its header OR any data row cell in that column matches `query`.
      - `IncludeOnly`: keep only matching columns.
      - `ExcludeOnly`: keep only non-matching columns.
      - Rows: all rows remain visible.
- **Presentation**:
  - `Presentation/Virtualization/VirtualizingTextLineList.cs`:
    - Optional filtered 1-based line number mapping (`int[]? _filteredLineNumbers`) so WPF `ListBox` virtualization continues to work cleanly while showing only included/excluded lines, preserving original 1-based line numbers.
  - `Presentation/Virtualization/VirtualizingCsvRowList.cs`:
    - Optional filtered 0-based row index mapping (`int[]? _filteredRowIndices`) so WPF `DataGrid` virtualization continues to work cleanly while showing only included/excluded rows, preserving original `RowNumber` and `RowIndex`.
  - `Presentation/Controls/TextFileViewerControl.xaml` & `.xaml.cs`:
    - Add filter mode `ComboBox` (`cmb_text_search_filter_mode`, tag `sc_combo`) right next to search controls in `tb_text_actions`: `All`, `Include Only`, `Exclude Only`.
    - Update `ExecuteSearch` / `NavigateToCurrentMatch` / `OnGoToLineClick` / `ResetSearchState` / `UpdateSearchVisuals` so:
      - In `All` mode: normal virtualized view over all lines with match highlighting.
      - In `IncludeOnly` mode: `lst_text_virtual.ItemsSource` shows only lines containing a match, preserving original line numbers and match highlighting; F5/Shift+F5 navigates properly to the mapped item index.
      - In `ExcludeOnly` mode: `lst_text_virtual.ItemsSource` shows only lines NOT containing a match, preserving original line numbers; badge/status clearly show filtered line count (`X/Y lines`).
  - `Presentation/Controls/CsvViewerControl.xaml` & `.xaml.cs`:
    - Add search bar controls in `tb_csv_actions`: `txt_csv_search`, `chk_csv_match_case`, `cmb_csv_search_filter_mode` (`All`, `Include Only`, `Exclude Only`), `cmb_csv_search_filter_target` (`Rows`, `Columns`), `btn_csv_search_clear`.
    - Apply row filtering via `VirtualizingCsvRowList` with mapped row indices (preserving original row numbers and cell/row highlights).
    - Apply column filtering by setting `DataGridColumn.Visibility` (`Visible`/`Collapsed`) cleanly.
    - Update `lbl_csv_info` and status bar with filtered row/column counts.
  - `Presentation/Controls/XlsxViewerControl.xaml` & `.xaml.cs`:
    - Enhance existing `txt_xlsx_search` area in `tb_xlsx_bar`: add `chk_xlsx_match_case`, `cmb_xlsx_search_filter_mode` (`All`, `Include Only`, `Exclude Only`), `cmb_xlsx_search_filter_target` (`Rows`, `Columns`), `btn_xlsx_search_clear`.
    - Apply row/column filtering using shared `TabularFilterService`.
    - Update `lbl_xlsx_info` and status bar with filtered row/column counts.
- **Tests**:
  - Expand `tests/TinyFileViewer.Tests/TextSearchServiceTests.cs` for `GetFilteredLineNumbers` (All, IncludeOnly, ExcludeOnly, case sensitivity, empty query, no matches).
  - Add `tests/TinyFileViewer.Tests/TabularFilterServiceTests.cs` for row & column include/exclude filtering, header matching, case sensitivity, empty query, all-filtered-out, and `VirtualizingCsvRowList` / `VirtualizingTextLineList` filtered indexing.
  - Add testcase doc in `testcases/TC_R0023_SearchIncludeExclude/scenario.md`.
