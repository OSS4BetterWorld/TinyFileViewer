# R0031 Execution Plan

1. **Tab Pinned Color Border**
   - Add `HighlightBrushHelper.ApplyTabHighlightBorder(Border border, Color? highlightColor, bool isActive)`.
   - Inactive pinned tab: pinned color as bottom border line only (`BorderThickness(0, 0, 0, 2.5)`), theme background `BgElevatedBrush`.
   - Active pinned tab: full border highlighted in pinned color (`BorderThickness(1.5, 1.5, 1.5, 2.5)`), translucent tinted background.
   - Unpinned tabs: keep theme brushes (`BgSelectedBrush`/`AccentBrush` when active, `BgElevatedBrush`/`BorderSubtleBrush` when inactive).
   - Call `ApplyTabHighlightBorder` in `MainWindow.BuildTabPill`.

2. **Text Compare Start/End Offset**
   - Extend `FileCompareOptions` with optional `int? StartOffset = null, int? EndOffset = null`.
   - Update `FileCompareService.NormalizeLines` to slice each line using 0-based `[start, end)` bounds (clamped safely to line length; empty if out of range or `end <= start`) before whitespace/case normalization.
   - Keep original lines in `DiffRow` so full lines remain visible in the diff view.
   - Add compact Start/End offset `TextBox` inputs and a clear button in `FileCompareControl.xaml` options toolbar (`tb_compare_options`).
   - Parse and validate offsets in `FileCompareControl.xaml.cs`, triggering comparison on Enter, LostFocus, Refresh, or Clear.

3. **Pinned Item Context Menu: Open All Same Name / Same Type**
   - Add `CompareTargetSelector.SelectFromOtherGroups(IEnumerable<PinnedDocumentGroup> groups, string currentGroupId, string targetFilePath, CompareGroupMode mode, IFileTypeDetector fileTypeDetector)`.
   - Add `"Open all same name ({count})"` and `"Open all same type ({count})"` menu items in `DocumentCenterControl.BuildPinnedRowContextMenu`.
   - Enable when matches > 0 and emit `OpenMultipleFilesRequested` with matched paths.

4. **Verification**
   - Add unit tests for offset-based text comparison edge cases and `CompareTargetSelector.SelectFromOtherGroups`.
   - Run `dotnet test`.
   - Commit all changes cleanly.
