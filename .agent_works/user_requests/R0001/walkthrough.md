# Execution Walkthrough (R0001)

## What Was Built
A Clean-Architecture WPF **Tiny File Viewer** (`net10.0-windows`) supporting Markdown, CSV/TSV, Images, and large Text/Code files.

### Key Components
1. **Virtualization & Caching Engine**:
   - `LineOffsetIndexer` streams files in 64KB chunks to build a `long[]` byte-offset line index without loading the full file into RAM.
   - `PagedTextFileSource` + `LruCache<int, TextLine[]>` loads 200-line pages on demand and tracks hit/miss stats.
   - `VirtualizingTextLineList` and `VirtualizingCsvRowList` implement `IList` so WPF `ListBox` and `DataGrid` materialize only visible viewport rows.
2. **Viewers & Copy Features**:
   - **Text Viewer** (`TextFileViewerControl`): Copy Full, Copy Selected Lines (`Ctrl+C`), Copy Line Range (From–To), Go to Line, Find Next.
   - **Markdown Viewer** (`MarkdownViewerControl`): Rendered `FlowDocumentScrollViewer` (native text selection & copy) + Virtualized Raw mode (auto-enabled for files > 2 MB).
   - **CSV Viewer** (`CsvViewerControl`): Virtualized `DataGrid` with RFC 4180 parser, delimiter auto-detection, cell/row selection, Copy Full CSV, and Copy Selected as CSV (with optional headers).
   - **Image Viewer** (`ImageViewerControl`): Zoom/pan, Copy Full Image, interactive rubber-band Region Selection + `CroppedBitmap` Copy Selected Region (`Ctrl+C`).
3. **Theming & Telemetry**:
   - `ThemeManager` with `DarkTheme.xaml`, `LightTheme.xaml`, `sc_*` style classes, and `+ Theme` custom `.xaml` loading.
   - `ViewerTelemetry` using `System.Diagnostics.ActivitySource`.

## Verification
- `dotnet build TinyFileViewer.csproj --no-restore`: **0 Warnings, 0 Errors**.
- `dotnet test tests/TinyFileViewer.Tests/TinyFileViewer.Tests.csproj --no-restore`: **15 Passed, 0 Failed**.
- Manual test scenarios documented in `testcases/TC001..TC006/scenario.md`.
