# Walkthrough R0019 — Full HTML File Support

## What Changed
1. **Extended HTML File Detection & Syntax Highlighting**:
   - `Application/Services/FileTypeDetector.cs`: Mapped `.xhtml`, `.shtml`, and `.svg` to `FileKind.Html` alongside `.html` and `.htm`.
   - `Infrastructure/Parsing/CodeSyntaxHighlighter.cs`: Added `.xhtml`, `.shtml`, and `.svg` to the `html` markup syntax rule.
   - `MainWindow.xaml.cs`: Added `*.xhtml;*.shtml;*.svg` to the Open File Dialog filters (`All Supported`, `Documents`, and `HTML Document`).

2. **Upgraded `HtmlViewerControl` (`Presentation/Controls/HtmlViewerControl.xaml` & `.xaml.cs`)**:
   - Implemented `IEditableDocumentControl` (`IsEditMode`, `HasUnsavedChanges`, `SetEditModeAsync`, `SaveAsync`, `SaveAsAsync`, `ConfirmDiscardOrSaveAsync`).
   - Replaced the plain read-only `TextBox` with an embedded `TextFileViewerControl` (`ctrl_html_source`) for syntax-highlighted source viewing, virtualized scrolling, line numbers, `Ctrl+F` search/replace, and full-buffer editing.
   - Added `Preview` / `Source (Syntax)` mode switching and Edit Mode `Split Preview` with 300ms debounced live `WebView2.NavigateToString` updates.
   - Preserved `WebView2` unavailable fallback to `ctrl_html_source`.

3. **MainWindow Integration**:
   - `MainWindow.xaml.cs`: Wired `FileKind.Html` to open `PagedTextFileSource` and call `HtmlViewerControl.LoadSourceAsync(...)`, added `HtmlViewerControl` refresh in `OnTabFileSavedAsync`, and ensured `IDisposable` viewer controls are disposed when tabs close.

4. **Tests & Scenarios**:
   - `tests/TinyFileViewer.Tests/CodeSyntaxHighlighterTests.cs`: Added test cases for `.html`, `.htm`, `.xhtml`, `.shtml`, and `.svg` classification and syntax language detection.
   - `testcases/TC_R0019_HtmlSupport/scenario.md`: Added manual/UI test scenario.
