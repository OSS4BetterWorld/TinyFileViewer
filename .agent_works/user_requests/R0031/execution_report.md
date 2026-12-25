# R0031 Execution Report

## Summary of Changes
1. **Tab pinned color border**
   - Added `HighlightBrushHelper.ApplyTabHighlightBorder` in [HighlightBrushHelper.cs](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/HighlightBrushHelper.cs):
     - Inactive pinned tab: pinned color rendered as bottom border line only (`Thickness(0, 0, 0, 2.5)`), theme background `BgElevatedBrush`.
     - Active pinned tab: full border highlighted in pinned color (`Thickness(1.5, 1.5, 1.5, 2.5)`) with translucent tinted background.
     - Unpinned tabs: theme brushes (`BgSelectedBrush`/`AccentBrush` when active, `BgElevatedBrush`/`BorderSubtleBrush` when inactive).
   - Updated `MainWindow.BuildTabPill` in [MainWindow.xaml.cs](file:///d:/DEV/vibelab/TinyFileViewer/MainWindow.xaml.cs) to call `ApplyTabHighlightBorder`.

2. **Text compare start/end offset**
   - Extended `FileCompareOptions` with optional `int? StartOffset = null` and `int? EndOffset = null` in [FileCompareModels.cs](file:///d:/DEV/vibelab/TinyFileViewer/Domain/FileCompareModels.cs).
   - Updated `FileCompareService.NormalizeLines` with `SliceLine` in [FileCompareService.cs](file:///d:/DEV/vibelab/TinyFileViewer/Application/Services/FileCompareService.cs) using 0-based `[start, end)` bounds (clamped safely; empty slice if out of range or `end <= start`), applied before whitespace/case normalization while keeping full original lines in diff output.
   - Added start/end offset `TextBox` inputs and a clear button (`×`) in [FileCompareControl.xaml](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/FileCompareControl.xaml) and wired parsing/validation/re-comparison in [FileCompareControl.xaml.cs](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/FileCompareControl.xaml.cs).

3. **Pinned item context menu: Open all same name / same type**
   - Added `CompareTargetSelector.SelectFromOtherGroups` in [CompareTargetSelector.cs](file:///d:/DEV/vibelab/TinyFileViewer/Application/Services/CompareTargetSelector.cs).
   - Added `"Open all same name ({count})"` and `"Open all same type ({count})"` menu items in `DocumentCenterControl.BuildPinnedRowContextMenu` ([DocumentCenterControl.xaml.cs](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/DocumentCenterControl.xaml.cs)).

## Verification
- Added unit tests in [FileCompareServiceTests.cs](file:///d:/DEV/vibelab/TinyFileViewer/tests/TinyFileViewer.Tests/FileCompareServiceTests.cs) and [MultiFileCompareTests.cs](file:///d:/DEV/vibelab/TinyFileViewer/tests/TinyFileViewer.Tests/MultiFileCompareTests.cs).
- Full test run: 282 passed, 2 pre-existing WPF AppDomain singleton failures (`ImageViewerControlTests`, `ImageAndThemeTests`).
- Targeted test run (`FileCompareServiceTests`, `MultiFileCompareTests`, `ImageAndThemeTests`): 25/25 passed.
