# R0024 Walkthrough: Save Selected Columns / Rows to Clipboard or File (CSV, XLSX)

## Changes Summary

### 1. Reusable Core Export Service
- Added [`Application/Services/TabularExportService.cs`](file:///d:/DEV/vibelab/TinyFileViewer/Application/Services/TabularExportService.cs):
  - Pure-C# selection slicing for `SelectedCells` (sparse mask preserving empty slots), `SelectedRows` (all visible columns), and `SelectedColumns` (all visible rows).
  - RFC 4180 CSV/TSV serialization (`FormatDelimited`) and extension-based format detection (`.csv`, `.tsv`, `.txt`, `.xlsx`).

### 2. Zero-Dependency XLSX Writer
- Added [`Infrastructure/Files/XlsxWorkbookWriter.cs`](file:///d:/DEV/vibelab/TinyFileViewer/Infrastructure/Files/XlsxWorkbookWriter.cs):
  - Writes valid single-sheet OpenXML `.xlsx` files using built-in `ZipArchive` and `XDocument` with inline strings (`t="inlineStr"`), `xml:space="preserve"` for padded text, sheet name sanitization, and invalid XML control-char stripping.
  - Round-trips cleanly with `XlsxWorkbookReader`.

### 3. Shared Save Dialog Helper
- Added [`Presentation/Controls/TabularExportDialogHelper.cs`](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/TabularExportDialogHelper.cs):
  - Shared `SaveFileDialog` prompt with format-aware defaults/filters and safe `IOException`/`UnauthorizedAccessException` handling.

### 4. CSV Viewer Updates
- Updated [`Presentation/Virtualization/VirtualizingCsvRowList.cs`](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Virtualization/VirtualizingCsvRowList.cs):
  - Added `GetAllRowIndices()` to export filtered or full visible row indices without allocating unnecessary row proxies.
- Updated [`Presentation/Controls/CsvViewerControl.xaml`](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/CsvViewerControl.xaml) and [`.xaml.cs`](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/CsvViewerControl.xaml.cs):
  - Added **Save Selected ▾** toolbar dropdown (`btn_csv_export_sel`) and matching grid context menu items to copy or save **Selection**, **Selected Row(s)**, or **Selected Column(s)** to clipboard or file (`.csv`, `.tsv`, `.xlsx`, `.txt`).
  - Refactored `Ctrl+C` / **Copy Selected** to use `TabularExportService`, respecting **Include Headers** and active search filters.

### 5. XLSX Viewer Updates
- Updated [`Presentation/Controls/XlsxViewerControl.xaml`](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/XlsxViewerControl.xaml) and [`.xaml.cs`](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/XlsxViewerControl.xaml.cs):
  - Added **Copy Selected** (`btn_xlsx_copy_sel`), **Save Selected ▾** (`btn_xlsx_export_sel`), and **Include Headers** (`chk_xlsx_include_headers`) to the toolbar, plus matching grid context menu actions.
  - Added `Ctrl+C` handling for selected cells as TSV (respecting headers, visible columns, and current sort/filter order).
  - Default file export format is `.xlsx` with `.csv`, `.tsv`, and `.txt` also available.

### 6. Verification
- Added [`tests/TinyFileViewer.Tests/TabularExportServiceTests.cs`](file:///d:/DEV/vibelab/TinyFileViewer/tests/TinyFileViewer.Tests/TabularExportServiceTests.cs) covering sparse cells, selected rows/columns with active filters, empty selection, RFC 4180 quoting, format detection, sheet name sanitization, and XLSX write/read round-trip.
- Added manual UI test scenario [`testcases/TC_R0024_TabularExportSelection/scenario.md`](file:///d:/DEV/vibelab/TinyFileViewer/testcases/TC_R0024_TabularExportSelection/scenario.md).
- `dotnet test tests/TinyFileViewer.Tests/TinyFileViewer.Tests.csproj --no-restore`: **204 passed, 1 failed (pre-existing unrelated `ImageAndThemeTests.ThemeManager_SupportsDarkLightAndCustomThemes`)**.
