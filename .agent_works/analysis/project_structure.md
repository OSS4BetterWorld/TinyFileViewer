# Project Structure Analysis

## Classification
- **Status**: Familiar Project Structure (Standard .NET 10 WPF Desktop Application)
- **Target Framework**: `net10.0-windows` (`UseWPF = true`, `Nullable = enable`, `ImplicitUsings = enable`)
- **Existing Files**:
  - `TinyFileViewer.slnx`
  - `TinyFileViewer.csproj`
  - `App.xaml` / `App.xaml.cs`
  - `MainWindow.xaml` / `MainWindow.xaml.cs`
  - `AssemblyInfo.cs`

## Proposed Clean Architecture Folder Layout
- `src/TinyFileViewer.Core/` (or folders within `TinyFileViewer` + separate `tests/TinyFileViewer.Tests/` project):
  - `Domain/` — Entities, Value Objects, Enums (`FileKind`, `TextLine`, `TextSelectionRange`, `ImageRegion`, `CsvDocumentInfo`, `ThemeDefinition`).
  - `Application/` — Interfaces & Services (`IFileIndexer`, `IPageCache<TKey, TValue>`, `IClipboardService`, `IMarkdownParser`, `ICsvParser`, `IThemeManager`, `FileViewerCoordinator`).
  - `Infrastructure/` — Implementations (`LineOffsetIndexer`, `LruCache<TKey, TValue>`, `StreamedTextFileSource`, `VirtualizedCsvSource`, `ImageLoaderService`, `WpfClipboardService`, `JsonThemeRepository`).
  - `Presentation/` — Views, ViewModels, Controls, Themes (`MainWindow`, `ViewModels/`, `Controls/TextFileViewerControl`, `Controls/MarkdownViewerControl`, `Controls/CsvViewerControl`, `Controls/ImageViewerControl`, `Themes/DarkTheme.xaml`, `Themes/LightTheme.xaml`).
- `tests/TinyFileViewer.Tests/` — xUnit test project covering indexing, LRU caching, CSV parsing, Markdown parsing, image region math, selection & copy formatting, and theme management.
