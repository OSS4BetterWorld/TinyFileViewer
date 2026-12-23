# Request R0016

- **User Request**: `fix bug: use click context menu "Compare With..." crash app`
- **Intent**: Bug fix
- **Root Cause**:
  1. Clicking `"Compare with..."` on a document tab's context menu calls `OpenCompareTab(tab.FilePath, null)`, which creates a `DocumentTab` with `IsCompare = true` and `FilePath = string.Empty`, then calls `ActivateTab(tab)` -> `RenderTabStrip()`.
  2. `MainWindow.RenderTabStrip()` (`MainWindow.xaml.cs:621`) unconditionally calls `_appDataStore.GetFileHighlightColor(tab.FilePath, ctrl_doc_center.ActiveGroupId)` even when `tab.IsCompare` is `true` (`tab.FilePath` is empty).
  3. `JsonAppDataStore.GetFileHighlightColor` calls `NormalizePath("")` -> `Path.GetFullPath("")`, throwing `System.ArgumentException: The path is empty. (Parameter 'path')`, crashing the application.
- **Scope**:
  - `MainWindow.xaml.cs`: Skip `GetFileHighlightColor` when `tab.IsCompare || string.IsNullOrWhiteSpace(tab.FilePath)`.
  - `Infrastructure/Persistence/JsonAppDataStore.cs`: Guard `GetFileHighlightColor` and `GetPinnedFileHighlightColor` against null/whitespace `filePath`.
  - `tests/TinyFileViewer.Tests/AppDataStoreTests.cs`: Add unit tests for empty/whitespace `filePath` in `GetFileHighlightColor` and `GetPinnedFileHighlightColor`.
  - `testcases/TC_R0016_CompareWithContextMenu/scenario.md`: Add manual/UI regression test scenario.
