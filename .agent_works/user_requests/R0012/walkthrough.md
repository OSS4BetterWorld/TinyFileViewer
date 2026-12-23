# R0012 - Walkthrough

## Summary
Implemented file comparison support across Domain, Application, and Presentation layers:

1. **Domain & Diff Engine**:
   - `Domain/FileCompareModels.cs`: `DiffLineKind`, `FileCompareOptions`, `DiffRow`, `DiffHunk`, `TextDiffResult`, `BinaryCompareMetadata`.
   - `Application/Interfaces/CoreInterfaces.cs`: Added `IFileCompareService`.
   - `Application/Services/FileCompareService.cs`: Implemented Myers' O(ND) diff algorithm with modified-line pairing, hunk grouping, whitespace/case normalization, SHA-256 binary metadata comparison, and `ViewerTelemetry` tracing.

2. **Themes & Compare UI**:
   - `Presentation/Themes/DarkTheme.xaml` & `LightTheme.xaml`: Added `DiffAddedBgBrush`, `DiffRemovedBgBrush`, `DiffModifiedBgBrush`, `DiffPlaceholderBgBrush`, `DiffAddedFgBrush`, `DiffRemovedFgBrush`, `DiffModifiedFgBrush`.
   - `Presentation/Controls/FileCompareControl.xaml(.cs)`: Added Side-by-Side & Unified text diff views, `Ignore Whitespace`, `Ignore Case`, `Only Diffs`, hunk navigation (`◀ Prev` / `Next ▶` / `F7` / `Shift+F7`), `Swap`, drag-and-drop, `Copy Diff`, Image side-by-side comparison, and Binary/Metadata comparison.

3. **Entry Points**:
   - `MainWindow.xaml(.cs)`: Added `Compare...` toolbar button (`Ctrl+D`), Compare tabs, and tab context menu (`Compare with...`, `Compare with Active Tab`).
   - `Presentation/Controls/DocumentCenterControl.xaml(.cs)`: Added `Compare (2)` button in the pinned files multi-select bar.
