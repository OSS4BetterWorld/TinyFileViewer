# Execution Plan R0002

## Architecture & Design Patterns
- **Clean Architecture**: Keep `Domain` (pure POCOs/records) and `Application` (`IAppDataStore`) independent of WPF. `Infrastructure` implements `JsonAppDataStore` using `System.Text.Json` with atomic file writes to `%LocalAppData%\TinyFileViewer\appdata.json`.
- **Observer / Event-driven State**: `MainWindow` coordinates `ClickToCopyEnabled` across open `DocumentTab` controls and syncs `IAppDataStore` on file open, tab close, and highlight updates.
- **OpenTelemetry (`ViewerTelemetry`)**: Instrument `AppDataStore.Load`, `AppDataStore.Save`, and `DocumentTab.Open`.

## Tasks
1. **T0001**: Domain & Application models + `JsonAppDataStore` in Infrastructure + Theme/Style fixes (`sc_input`, `sc_combo`, `sc_toggle_btn`, `HighlightBgBrush`).
2. **T0002**: Multi-tab `MainWindow` + Topbar updates (remove recent dropdown, add `Click to Copy` toggle) + `DocumentCenterControl` (Recent list + Pinned document groups).
3. **T0003**: Zoom/Pan, Click-to-Copy, and persistent Highlighting in `ImageViewerControl`, `CsvViewerControl`, `MarkdownViewerControl`, and `TextFileViewerControl`.
4. **T0004**: Unit tests (`AppDataStoreTests`) + full `dotnet build` & `dotnet test` verification + `walkthrough.md` & `execution_report.md`.
