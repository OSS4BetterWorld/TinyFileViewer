# Request R0002

## User Request
- Fix bug: input background still bright when in dark mode
- Remove recent dropdown in topbar
- Allow zoom/pan
- Add toggle button on Topbar: Click to copy:
  - Click on any cell or row to copy text value (CSV)
  - Click on image to copy full image (Image)
  - Click on text section (Markdown) to copy a text section
- Allow user highlight cells, rows for CSV (save highlight setting in AppData)
- Allow user highlight lines, section for Markdown (save highlight setting in AppData)
- Allow open multiple documents (each doc is a tab)
- Add Document Center (home page, when no file open):
  - Display recent list
  - Display pinned document groups (tabs)

## Scope
- `Domain/`: Models for AppData persistence (`AppDataState`, `PinnedDocumentGroup`, `RecentDocumentEntry`, `CsvHighlightData`, `MarkdownHighlightData`).
- `Application/`: `IAppDataStore` interface for loading/saving recent files, pinned groups, and per-file highlights.
- `Infrastructure/`: `JsonAppDataStore` persisting to `%LocalAppData%\TinyFileViewer\appdata.json`.
- `Presentation/Themes/`: Fix `sc_input` and `sc_combo` templates for Dark/Light themes; add `HighlightBgBrush` and `sc_toggle_btn` / `sc_tab` styles.
- `Presentation/Controls/`:
  - `DocumentCenterControl`: Home page with Recent List and Pinned Document Groups.
  - `CsvViewerControl`: Zoom/pan, Click-to-Copy cell/row, persistent cell/row highlighting.
  - `MarkdownViewerControl`: Zoom/pan, Click-to-Copy section, persistent line/section highlighting.
  - `TextFileViewerControl`: Zoom/pan, Click-to-Copy line, persistent line highlighting (shared with Markdown raw mode).
  - `ImageViewerControl`: Drag-to-pan + zoom, Click-to-Copy full image.
- `MainWindow`: Remove recent dropdown, add `Click to Copy` toggle button, multi-tab document management, Home/Document Center integration.
- `tests/TinyFileViewer.Tests/`: Unit tests for `JsonAppDataStore`, highlight models, pinned groups, and recent documents.
