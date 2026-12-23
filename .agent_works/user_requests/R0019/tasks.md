# Tasks R0019

- [x] **T0001**: Add `.xhtml`, `.shtml`, `.svg` to `FileTypeDetector`, `CodeSyntaxHighlighter`, and `MainWindow` file filters.
- [x] **T0002**: Upgrade `HtmlViewerControl` (`xaml` + `xaml.cs`) to implement `IEditableDocumentControl` with syntax-highlighted `TextFileViewerControl` source view and live split `WebView2` preview.
- [x] **T0003**: Wire `HtmlViewerControl` in `MainWindow.xaml.cs` (`OpenFileAsync`, `OnTabFileSavedAsync`, `CloseTabAsync`).
- [x] **T0004**: Add unit tests & `testcases/TC_R0019_HtmlSupport/scenario.md`, verify `dotnet build` & `dotnet test`, write reports, and commit.
