# R0012 - User Request

## Raw Request
- allow user to compare files

## Intent & Working Scope
- Add a clean, extensible **File Comparison** feature to `TinyFileViewer` following Clean Architecture + MVVM/Control patterns.
- Support:
  1. **Text / Code / Markdown / CSV / HTML comparison**: Side-by-side and Unified line-by-line diff (Myers diff algorithm), diff statistics (`+added`, `-removed`, `~modified`), hunk navigation (`Prev`/`Next`, `F7`/`Shift+F7`), `Ignore Whitespace`, `Ignore Case`, `Only Diffs` filter, `Swap`, and `Click-to-Copy` / `Ctrl+C`.
  2. **Image comparison**: Side-by-side image preview with dimensions, file size, format, and pixel difference summary when comparing two image files.
  3. **Binary / Metadata comparison**: Fallback comparison of file size, last modified timestamp, and SHA-256 hash when comparing non-text/mismatched files.
  4. **Entry points**: `Compare...` button in `MainWindow` header (`Ctrl+D`), tab context menu (`Compare with...`, `Compare with Active Tab`), and `Compare (2)` in `DocumentCenterControl` multi-select bar.
