# R0024 Execution Plan

## Architecture & Design Patterns
- **Clean Architecture**:
  - `TabularExportService` lives in `Application/Services/` (zero WPF dependencies, fully testable).
  - `XlsxWorkbookWriter` lives in `Infrastructure/Files/` (matches `XlsxWorkbookReader` conventions).
  - `TabularExportDialogHelper` lives in `Presentation/Controls/` to keep `CsvViewerControl` and `XlsxViewerControl` DRY.
- **Strategy / Enum Dispatch**: `TabularExportFormat` (`Csv`, `Tsv`, `Xlsx`) and `TabularExportScope` (`SelectedCells`, `SelectedRows`, `SelectedColumns`) cleanly separate *what* to extract from *how* to serialize it.

## Tasks
1. **T0001**: Implement `TabularExportService` (selection slicing, formatting for CSV/TSV, sparse cell handling) and `XlsxWorkbookWriter` (OpenXML inline-string writer using `ZipArchive`).
2. **T0002**: Add `TabularExportDialogHelper` for shared Save File dialog, format resolution by extension, and file writing.
3. **T0003**: Update `CsvViewerControl` (XAML + code-behind) with Copy/Save Selected Cells, Selected Rows, and Selected Columns (toolbar dropdown menu + context menu).
4. **T0004**: Update `XlsxViewerControl` (XAML + code-behind) with Include Headers toggle, Copy/Save Selected Cells, Selected Rows, and Selected Columns (toolbar + `Ctrl+C` + context menu).
5. **T0005**: Add `TabularExportServiceTests` covering slicing, formatting, escaping, and XLSX round-trip; run `dotnet test`.
6. **T0006**: Write `testcases/TC_R0024_TabularExportSelection/scenario.md`, task summary, and `walkthrough.md`.
