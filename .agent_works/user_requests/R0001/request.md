# User Request R0001

## Raw Request
Create a Tiny File Viewer:
- Support viewing many files: Markdown, image, CSV (and general text/code/log files).
- Use best techniques & practices for viewing long content files (virtual list, cache, line-offset indexing, lazy loading).
- Allow select / copy full content or just a section of content (text file, Markdown file, CSV file).
- Allow copy full image or just a region of image.

## Intent Classification
- **Type**: New Feature / Application Implementation
- **Platform**: Windows Desktop (.NET 10 WPF - `TinyFileViewer.csproj`)
- **Scope**:
  1. Clean Architecture layered structure (`Domain`, `Application`, `Infrastructure`, `Presentation`).
  2. Virtualized & cached file reading engine (line-offset indexer + LRU page cache + streaming).
  3. File viewers:
     - Virtualized Text / Raw Viewer (with line selection, range selection, Copy Full, Copy Section).
     - Markdown Viewer (Rendered FlowDocument with native text selection + Virtualized Raw/Source mode).
     - CSV Viewer (Virtualized DataGrid with LRU row cache, cell/row/range selection, Copy Full, Copy Section).
     - Image Viewer (Zoom/Pan, Copy Full Image, interactive rubber-band Region Selection + `CroppedBitmap` Copy Region).
  4. UI Design & Theme System: `sc_*` style classes, named `id`s, Dark & Light default themes + custom theme extensibility.
  5. Automated Unit Tests + `./testcases/{testcase_no}/scenario.md`.
