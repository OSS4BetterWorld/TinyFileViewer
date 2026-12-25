# R0024: Save Selected Columns / Rows to Clipboard or File (CSV, XLSX)

## User Request
> update CSV, XLSX: allow user to save selected columns / rows to clipboard or file

## Intent & Scope
- **Category**: Feature Enhancement (Tabular Export for CSV and XLSX viewers)
- **Affected Layers**:
  - `Application/Services/TabularExportService.cs` — Pure C# reusable selection slicing and formatting service (CSV, TSV, JSON, header inclusion, sparse cell vs full selected rows vs full selected columns).
  - `Infrastructure/Files/XlsxWorkbookWriter.cs` — Zero-dependency OpenXML `.xlsx` writer (built-in `ZipArchive` + `XDocument`, inline strings) compatible with `XlsxWorkbookReader`.
  - `Presentation/Controls/TabularExportDialogHelper.cs` — Shared WPF SaveFileDialog & export status helper (reused by both CSV and XLSX viewers).
  - `Presentation/Controls/CsvViewerControl.xaml` & `.xaml.cs` — Add "Save Selected…" button/menu and context menu actions for Copy/Save Selected Cells, Selected Rows, and Selected Columns to clipboard or file (CSV, TSV, XLSX).
  - `Presentation/Controls/XlsxViewerControl.xaml` & `.xaml.cs` — Add "Include Headers", "Copy Selected", "Save Selected…" toolbar controls, `Ctrl+C` selection copy respecting headers & visible columns, and context menu actions for Copy/Save Selected Cells, Selected Rows, and Selected Columns to clipboard or file (XLSX, CSV, TSV).
  - `tests/TinyFileViewer.Tests/TabularExportServiceTests.cs` — Unit tests covering selection slicing, header inclusion, sparse cells, full rows, full columns, CSV/TSV formatting, and `.xlsx` write+read round-trip via `XlsxWorkbookReader`.
  - `testcases/TC_R0024_TabularExportSelection/scenario.md` — Manual/UI test scenario covering CSV and XLSX copy/save flows.

## Constraints & Non-Goals
- Do not revert or modify existing uncommitted changes from R0020–R0023.
- Respect currently active search filters (visible rows and visible columns) when exporting selected columns (all visible rows) or selected rows (all visible columns).
- Maintain existing `sc_` style classes and `x:Name` identifiers for all new controls; support both Dark and Light themes via `DynamicResource`/`StaticResource`.
- No new NuGet dependencies.
