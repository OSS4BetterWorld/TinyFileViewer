# Request R0019 — Full HTML File Support

## User Request
- Support HTML files with:
  1. **Edit Mode, Live Split Preview, and Syntax-Highlighted Source View** (matching the Markdown viewer experience).
  2. **Additional HTML-related extensions** (`.html`, `.htm`, `.xhtml`, `.shtml`, `.svg`).

## Scope
- `Application/Services/FileTypeDetector.cs`: Map `.xhtml`, `.shtml`, `.svg` to `FileKind.Html` (alongside `.html`, `.htm`).
- `Infrastructure/Parsing/CodeSyntaxHighlighter.cs`: Include `.xhtml`, `.shtml`, `.svg` in the `html` markup syntax rule.
- `Presentation/Controls/HtmlViewerControl.xaml` & `HtmlViewerControl.xaml.cs`:
  - Upgrade to implement `IEditableDocumentControl` (Edit Mode, `HasUnsavedChanges`, `SaveAsync`, `SaveAsAsync`, `ConfirmDiscardOrSaveAsync`).
  - Embed `TextFileViewerControl` (`ctrl_html_source`) for virtualized, syntax-highlighted source viewing, `Ctrl+F` search/replace, line numbers, click-to-copy, and full-buffer editing.
  - Support **Preview**, **Source (Syntax)**, and **Edit Mode + Split Preview** (live debounced `WebView2.NavigateToString` or file reload) with WebView2 unavailable fallback to Source view.
- `MainWindow.xaml.cs`:
  - Update Open File Dialog filters to include `*.xhtml;*.shtml;*.svg`.
  - Wire `FileKind.Html` with `PagedTextFileSource`, `IClipboardService`, `ISyntaxHighlighter`, `ITextDocumentService`.
  - Handle `HtmlViewerControl` in `OnTabFileSavedAsync` and dispose `IDisposable` viewer controls on tab close.
- `tests/TinyFileViewer.Tests/` & `testcases/TC_R0019_HtmlSupport/scenario.md`:
  - Add unit tests for HTML extension detection, syntax highlighting of `.html`/`.htm`/`.xhtml`/`.shtml`/`.svg`, and `PinnedDocumentSorter` / `FileCompareControl` compatibility.
