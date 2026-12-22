# TC004 — View CSV (Virtualized DataGrid) & Copy Full / Section

- **Requirement**: Support viewing CSV files with virtualization/cache and copying full or selected sections.
- **Steps**:
  1. Open a `.csv` or `.tsv` file.
  2. Verify `dg_csv_virtual` displays headers and rows with auto-detected delimiter.
  3. Select specific cells or rows and click `Copy Selected` (`btn_csv_copy_sel`) or press `Ctrl+C`.
  4. Click `Copy Full CSV` (`btn_csv_copy_full`).
- **Expected Result**: Selected cells/rows are formatted as valid RFC 4180 CSV (with optional headers); full CSV copies entire file.
- **Automated Coverage**: `CsvViewerTests.Parser_HandlesQuotesEscapesAndDelimiterDetection`, `CsvViewerTests.VirtualizedCsvSource_ReadsHeadersRowsAndFormatsSelection`.
