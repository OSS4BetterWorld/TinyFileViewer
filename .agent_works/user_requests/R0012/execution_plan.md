# R0012 - Execution Plan

1. **Domain & Application Diff Engine (`Domain/FileCompareModels.cs`, `Application/Interfaces/CoreInterfaces.cs`, `Application/Services/FileCompareService.cs`)**
   - Define `DiffLineKind`, `DiffRow`, `DiffHunk`, `TextDiffResult`, `FileCompareOptions`, and `BinaryCompareMetadata`.
   - Implement `IFileCompareService` and `FileCompareService` with Myers LCS diff, modified-line pairing, hunk grouping, whitespace/case options, SHA-256 binary metadata comparison, and `ViewerTelemetry` tracing.

2. **Theme Brushes & `FileCompareControl` (`Presentation/Themes/DarkTheme.xaml`, `LightTheme.xaml`, `Presentation/Controls/FileCompareControl.xaml(.cs)`)**
   - Add theme-aware diff brushes (`DiffAddedBgBrush`, `DiffRemovedBgBrush`, `DiffModifiedBgBrush`, `DiffPlaceholderBgBrush`, `DiffAddedFgBrush`, `DiffRemovedFgBrush`) to both `DarkTheme.xaml` and `LightTheme.xaml`.
   - Build `FileCompareControl` implementing `IDocumentViewerControl` with:
     - Left/Right file selectors (open tabs dropdown + Browse button + drag-and-drop + Swap).
     - Side-by-Side virtualized diff view & Unified diff view toggle.
     - Diff options (`Ignore Whitespace`, `Ignore Case`, `Only Diffs`) and hunk navigation (`Prev`/`Next`).
     - Image side-by-side comparison mode & Binary/Metadata comparison mode.

3. **MainWindow & DocumentCenter Integration (`MainWindow.xaml(.cs)`, `DocumentCenterControl.xaml(.cs)`)**
   - Add `Compare...` button (`btn_compare_files`) in `MainWindow.xaml` and `Ctrl+D` / `F7` / `Shift+F7` shortcuts in `MainWindow.xaml.cs`.
   - Support Compare tabs in `MainWindow`, plus tab context menu (`Compare with...`, `Compare with Active Tab`).
   - Add `Compare (2)` button (`btn_dc_compare_selected`) in `DocumentCenterControl` when 2 pinned files are selected.

4. **Tests, Testcase & Verification (`tests/TinyFileViewer.Tests/FileCompareServiceTests.cs`, `testcases/TC014/scenario.md`)**
   - Add unit tests for `FileCompareService` (identical files, additions, removals, modifications, hunks, ignore whitespace/case, binary SHA-256 comparison).
   - Add manual/UI testcase `testcases/TC014/scenario.md`.
   - Run `dotnet test` and commit all changes.
