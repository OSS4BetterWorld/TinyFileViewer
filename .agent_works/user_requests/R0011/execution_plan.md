# R0011 - Execution Plan

1. **XLSX Row & Cell Highlighting (`AppDataModels.cs`, `CoreInterfaces.cs`, `JsonAppDataStore.cs`, `XlsxViewerControl.xaml(.cs)`)**
   - Add `XlsxHighlights` (`Dictionary<string, Dictionary<string, CsvHighlightData>>`, keyed by file path then sheet name) to `AppDataState`, with `GetXlsxHighlights` and `SaveXlsxHighlights` on `IAppDataStore` and `JsonAppDataStore`.
   - Wrap XLSX rows in `XlsxRowProxy(int RowIndex, string[] Values)` so row indices remain stable under filtering/sorting.
   - Add multi-color highlight selector (`cmb_xlsx_highlight_color`), `Highlight Cell(s)` (`Ctrl+H`), `Highlight Row(s)`, `Clear Highlights`, and context menu items to `XlsxViewerControl`, matching `CsvViewerControl`.
   - Pass `_appDataStore` to `XlsxViewerControl.LoadWorkbook` in `MainWindow.OpenFileAsync`.

2. **DOCX View-Only Support (`Domain/DocxModels.cs`, `CoreInterfaces.cs`, `Infrastructure/Files/DocxDocumentReader.cs`, `Presentation/Controls/DocxViewerControl.xaml(.cs)`)**
   - Add `FileKind.Docx` and map `.docx` in `FileTypeDetector`.
   - Implement `IDocxDocumentReader` & `DocxDocumentReader` using `ZipArchive` + `XDocument` to parse paragraphs, headings, lists, bold/italic/underline/strikethrough runs, hyperlinks, and tables.
   - Implement `DocxViewerControl` rendering `DocxDocumentData` into a theme-aware `FlowDocumentScrollViewer` with zoom and copy-all-text.

3. **HTML & PDF View-Only Support (`TinyFileViewer.csproj`, `FileKind.cs`, `FileTypeDetector.cs`, `HtmlViewerControl.xaml(.cs)`, `PdfViewerControl.xaml(.cs)`)**
   - Reference locally cached `Microsoft.Web.WebView2` (`1.0.4314.35`).
   - Add `FileKind.Html` (`.html`, `.htm`) and `FileKind.Pdf` (`.pdf`).
   - Implement `HtmlViewerControl` (rendered WebView2 preview + View Source toggle + Reload + fallback if WebView2 runtime is unavailable).
   - Implement `PdfViewerControl` (WebView2 native PDF viewer + Reload + Open External + fallback message if WebView2 runtime is unavailable).
   - Wire `FileKind.Docx`, `FileKind.Html`, and `FileKind.Pdf` in `MainWindow.OpenFileAsync` and `OpenFileDialog` filters.

4. **Tests & Verification**
   - Add unit tests for `GetXlsxHighlights`/`SaveXlsxHighlights` (per-sheet isolation + persistence), `FileTypeDetector` (`.docx`, `.html`, `.htm`, `.pdf`), and `DocxDocumentReader` (headings, formatted runs, lists, tables).
   - Run `dotnet test` and commit all changes.
