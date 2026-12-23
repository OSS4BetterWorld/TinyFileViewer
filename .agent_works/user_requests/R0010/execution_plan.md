# R0010 - Execution Plan

1. **Edit Mode Save UX (`MainWindow.xaml` / `MainWindow.xaml.cs`)**
   - Add a non-blocking toast popup notification (`toast_notification`) in `MainWindow.xaml` with auto-dismiss timer (`DispatcherTimer`) and manual close button.
   - In `OnTabFileSavedAsync`, if the saved viewer is in edit mode, switch it back to read-only mode (`SetEditModeAsync(false)`), sync the edit mode button, and show the popup notification.

2. **Pinned Document Group Multi-Select (`DocumentCenterControl.xaml` / `DocumentCenterControl.xaml.cs`)**
   - Add a multi-select toolbar (`sp_pinned_multiselect_bar`) with Select All checkbox, selection count, Open Selected, Set Color, Unpin Selected, and Clear Selection buttons.
   - Add selection checkboxes to each pinned row and maintain `_selectedPinnedPaths` per active group.
   - Reuse the color picker popup logic for both single-item and multi-select highlight updates.

3. **Shared Pinned Highlight Lookup & Recent/Tab Highlighting (`CoreInterfaces.cs`, `JsonAppDataStore.cs`, `HighlightBrushHelper.cs`, `DocumentCenterControl.xaml.cs`, `MainWindow.xaml.cs`)**
   - Add `GetFileHighlightColor(string filePath, string? preferredGroupId = null)` to `IAppDataStore` and `JsonAppDataStore`.
   - Extract a shared `HighlightBrushHelper.ApplyRowHighlightBorder` helper for pinned and recent rows.
   - Apply pinned highlight color to `BuildRecentRow` in `DocumentCenterControl` and to tab pills in `MainWindow.RenderTabStrip`.
   - Raise `PinnedFilesChanged` from `DocumentCenterControl` so `MainWindow` re-renders tab highlights when pinned colors or memberships change.

4. **XLSX Support (`Domain/FileKind.cs`, `FileTypeDetector.cs`, `CoreInterfaces.cs`, `Infrastructure/Files/XlsxWorkbookReader.cs`, `Presentation/Controls/XlsxViewerControl.xaml(.cs)`, `MainWindow.xaml.cs`)**
   - Add `FileKind.Xlsx` and map `.xlsx` in `FileTypeDetector`.
   - Implement `IXlsxWorkbookReader` & `XlsxWorkbookReader` using `System.IO.Compression.ZipArchive` and `System.Xml.Linq` (supports multi-sheet workbooks, shared strings, inline strings, cell references with sparse columns/rows, boolean/numeric/formula cached values).
   - Implement `XlsxViewerControl` with sheet tabs, first-row-header toggle, search/filter, zoom, click-to-copy, and theme refresh.
   - Wire `FileKind.Xlsx` in `MainWindow.OpenFileAsync` and update `OpenFileDialog` filters.

5. **Tests & Verification**
   - Add unit tests for `GetFileHighlightColor`, `FileTypeDetector` (`.xlsx`), and `XlsxWorkbookReader` (multi-sheet, shared strings, inline strings, sparse cells, error handling).
   - Run `dotnet test` and commit all changes.
