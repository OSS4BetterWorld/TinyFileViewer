# Execution Plan R0019 — Full HTML File Support

## Architecture & Design
- Reuse `TextFileViewerControl` inside `HtmlViewerControl` (Composite/Adapter pattern, matching `MarkdownViewerControl`) so HTML source viewing and editing inherit virtualized rendering, `CodeSyntaxHighlighter` markup highlighting, `Ctrl+F` search/replace, encoding/BOM/line-ending preservation, and `IEditableDocumentControl` lifecycle without duplicating editor code.
- Keep `WebView2` (`wv_html_preview`) for rendered HTML/SVG preview, with debounced live preview (`DispatcherTimer`, 300ms) using `NavigateToString` when in Edit + Split Preview mode, and `Source = new Uri(_filePath)` when viewing saved files on disk.
- Gracefully fall back to `ctrl_html_source` when WebView2 runtime is unavailable.

## Tasks
1. **T0001**: Extend `FileTypeDetector` and `CodeSyntaxHighlighter` for `.xhtml`, `.shtml`, `.svg` and update `MainWindow.xaml.cs` Open File Dialog filters.
2. **T0002**: Upgrade `HtmlViewerControl.xaml` and `HtmlViewerControl.xaml.cs` with `TextFileViewerControl` source/editor pane, Split Preview, `IEditableDocumentControl`, and WebView2 live preview + fallback.
3. **T0003**: Wire `MainWindow.xaml.cs` (`OpenFileAsync`, `OnTabFileSavedAsync`, `CloseTabAsync`) for editable `HtmlViewerControl`.
4. **T0004**: Add unit tests in `tests/TinyFileViewer.Tests/` and testcase scenario in `testcases/TC_R0019_HtmlSupport/scenario.md`, run `dotnet test`, and commit.
