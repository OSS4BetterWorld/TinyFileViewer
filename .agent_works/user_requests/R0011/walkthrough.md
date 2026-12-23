# Walkthrough - R0011

## Summary of Changes
1. **XLSX Row & Cell Highlighting (`AppDataModels.cs`, `CoreInterfaces.cs`, `JsonAppDataStore.cs`, `XlsxViewerControl.xaml(.cs)`, `MainWindow.xaml.cs`)**
   - Added `XlsxHighlights` to `AppDataState` with `GetXlsxHighlights` and `SaveXlsxHighlights` (keyed by file path and sheet name).
   - Updated `XlsxViewerControl` with `XlsxRowProxy`, multi-color highlight selector (`cmb_xlsx_highlight_color`), `Highlight Cell(s)` (`Ctrl+H`), `Highlight Row(s)`, `Clear Highlights`, and context menu actions.

2. **DOCX View-Only Support (`DocxModels.cs`, `CoreInterfaces.cs`, `DocxDocumentReader.cs`, `DocxViewerControl.xaml(.cs)`)**
   - Added `FileKind.Docx` and `.docx` detection.
   - Implemented `DocxDocumentReader` (built-in `ZipArchive` + `XDocument`) parsing headings, paragraphs, lists, bold/italic/underline/strikethrough/monospace runs, hyperlinks, and tables.
   - Implemented `DocxViewerControl` using a theme-aware `FlowDocumentScrollViewer` with zoom and copy-all-text.

3. **HTML & PDF View-Only Support (`TinyFileViewer.csproj`, `FileKind.cs`, `FileTypeDetector.cs`, `HtmlViewerControl.xaml(.cs)`, `PdfViewerControl.xaml(.cs)`, `MainWindow.xaml.cs`)**
   - Referenced locally cached `Microsoft.Web.WebView2` (`1.0.4314.35`).
   - Added `FileKind.Html` (`.html`, `.htm`) and `FileKind.Pdf` (`.pdf`).
   - Implemented `HtmlViewerControl` (WebView2 preview + View Source toggle + Reload + Open in Browser + zoom + fallback).
   - Implemented `PdfViewerControl` (WebView2 native PDF viewer + Reload + Open External + zoom + fallback).

4. **Tests**
   - Added `XlsxHighlights_SaveAndReload_PersistsPerSheetRowsAndCells` in `tests/TinyFileViewer.Tests/AppDataStoreTests.cs`.
   - Added `tests/TinyFileViewer.Tests/DocxDocumentReaderTests.cs`.
