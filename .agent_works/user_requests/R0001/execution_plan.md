# Execution Plan (R0001)

## Goal
Build a fast, extensible, Clean-Architecture WPF **Tiny File Viewer** supporting Markdown, Image, CSV, and Text/Code files with virtualized long-file viewing, LRU caching, partial/full text & CSV copy, and full/region image copy, plus Dark/Light/Custom themes and comprehensive tests.

## Phases
1. **Project & Test Scaffolding**: Organize Clean Architecture folders, add `tests/TinyFileViewer.Tests` (xUnit), configure `ActivitySource` tracing.
2. **Core Domain & Caching Engine**: Implement `LruCache<TKey, TValue>`, `LineOffsetIndexer` (streaming byte-offset index), `PagedTextFileSource`, `CsvParser` & `VirtualizedCsvSource`, `MarkdownParser`, and `ImageRegionCalculator`.
3. **Application Services**: Implement `FileTypeDetector`, `ClipboardService` (WPF + testable interface), `ThemeManager` (Dark, Light, Custom).
4. **Presentation (UI + Virtualized Controls)**:
   - `MainWindow`: File browser/open, drag-and-drop, recent files, theme switcher, status bar (file size, encoding, line count, cache stats, selection info).
   - `TextFileViewerControl`: Virtualized `ListBox`/`ItemsControl` with line numbers, range selection, Copy Full, Copy Selected Section, Find.
   - `MarkdownViewerControl`: Rendered `FlowDocumentScrollViewer` (native select/copy) + toggleable Virtualized Raw Source mode.
   - `CsvViewerControl`: Virtualized `DataGrid` (`EnableRowVirtualization`, `EnableColumnVirtualization`) backed by `VirtualizedCsvSource`, cell/row selection, Copy Full CSV, Copy Selected Section.
   - `ImageViewerControl`: Zoom/Pan, Copy Full Image, interactive rubber-band Region Selection + Copy Region (`CroppedBitmap`).
5. **Testing & Documentation**: Write xUnit tests for all core/application/infrastructure components, create `./testcases/TC001..TC006/scenario.md`, build & run all tests, and generate `walkthrough.md`.
