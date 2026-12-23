# Execution Report R0019 — Full HTML File Support

## Status
- **Result**: Completed
- **Build**: `TinyFileViewer` & `TinyFileViewer.Tests` built with 0 errors.
- **Tests**: `dotnet test tests/TinyFileViewer.Tests/TinyFileViewer.Tests.csproj --no-restore` — **160 passed, 0 failed, 0 skipped**.

## Summary of Changes
- `Application/Services/FileTypeDetector.cs`: Added `.xhtml`, `.shtml`, `.svg` to `FileKind.Html`.
- `Infrastructure/Parsing/CodeSyntaxHighlighter.cs`: Added `.xhtml`, `.shtml`, `.svg` to `html` markup syntax rule.
- `Presentation/Controls/HtmlViewerControl.xaml` & `Presentation/Controls/HtmlViewerControl.xaml.cs`: Added `IEditableDocumentControl` support, embedded `TextFileViewerControl` for syntax-highlighted source & editing, and live split `WebView2` preview.
- `MainWindow.xaml.cs`: Updated Open File Dialog filters, wired `FileKind.Html` with `PagedTextFileSource`, handled `HtmlViewerControl` in `OnTabFileSavedAsync`, and disposed `IDisposable` viewer controls on tab close.
- `tests/TinyFileViewer.Tests/CodeSyntaxHighlighterTests.cs`: Added 9 new test cases for HTML-family extension detection and syntax mapping.
- `testcases/TC_R0019_HtmlSupport/scenario.md`: Added UI test scenario.
