# Walkthrough - R0010

## Summary of Changes
1. **Edit Mode Save UX (`MainWindow.xaml`, `MainWindow.xaml.cs`)**
   - Added a non-blocking toast notification popup (`toast_notification`) with auto-dismiss timer (`DispatcherTimer`) and manual close button.
   - Updated `OnTabFileSavedAsync` to switch an active `IEditableDocumentControl` back to read-only mode (`SetEditModeAsync(false)`), sync `btn_edit_mode`, and display the save toast notification.

2. **Pinned Document Group Multi-Select (`DocumentCenterControl.xaml`, `DocumentCenterControl.xaml.cs`)**
   - Added `bar_dc_pinned_multiselect` with Select All checkbox, selection count, Open Selected, Set Color, Unpin Selected, and Clear Selection actions.
   - Added per-row selection checkboxes in `BuildPinnedRow` backed by `_selectedPinnedPaths`.
   - Refactored `OpenHighlightColorPicker` so both single-file and multi-select bulk color actions share the same popup.

3. **Recent List & Tab Highlighting (`CoreInterfaces.cs`, `JsonAppDataStore.cs`, `HighlightBrushHelper.cs`, `DocumentCenterControl.xaml.cs`, `MainWindow.xaml.cs`)**
   - Added `IAppDataStore.GetFileHighlightColor(filePath, preferredGroupId)` to resolve a file's pinned highlight color from the active group first, falling back to other pinned groups in the active workspace.
   - Extracted `HighlightBrushHelper.TryParseHexColor` and `HighlightBrushHelper.ApplyRowHighlightBorder` to style pinned rows, recent rows (`BuildRecentRow`), and open document tab pills (`RenderTabStrip`) consistently.
   - Added `DocumentCenterControl.PinnedFilesChanged` so `MainWindow` refreshes tab highlights when pinned files or colors change.

4. **XLSX Support (`Domain/FileKind.cs`, `Domain/XlsxModels.cs`, `FileTypeDetector.cs`, `CoreInterfaces.cs`, `Infrastructure/Files/XlsxWorkbookReader.cs`, `Presentation/Controls/XlsxViewerControl.xaml(.cs)`, `MainWindow.xaml.cs`)**
   - Added `FileKind.Xlsx` and `.xlsx` detection in `FileTypeDetector`.
   - Implemented `XlsxWorkbookReader` using `System.IO.Compression.ZipArchive` and `System.Xml.Linq` (multi-sheet, shared strings, inline strings, booleans, sparse cell references).
   - Implemented `XlsxViewerControl` with sheet tabs, first-row-header toggle, row filter, zoom controls, click-to-copy, and context menu copy actions.

5. **Tests**
   - Added `GetFileHighlightColor_PrefersActiveGroupAndFallsBackToAnyPinnedGroup` in `tests/TinyFileViewer.Tests/AppDataStoreTests.cs`.
   - Added `tests/TinyFileViewer.Tests/XlsxWorkbookReaderTests.cs`.
