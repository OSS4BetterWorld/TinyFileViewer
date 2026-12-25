# R0014 - Walkthrough

## Summary
Updated `FileCompareControl` with a bottom **Line Compare Viewer** panel and synchronized line wrap:

1. **Line Compare Viewer Panel (`Presentation/Controls/FileCompareControl.xaml`)**:
   - Added `btn_compare_line_panel` (`Line Compare`) toggle button in `tb_compare_options`.
   - Added `splitter_line_compare` (`GridSplitter`) and `panel_line_compare` at the bottom of `FileCompareControl`.
   - Displays the selected diff row with **Left line in Row 1** (`txt_line_compare_left`) and **Right line in Row 2** (`txt_line_compare_right`), along with line numbers (`LEFT L#`, `RIGHT L#`) and diff status metadata (`lbl_line_compare_meta`), plus a close button (`btn_line_compare_close`).

2. **Selection & Wrap Synchronization (`Presentation/Controls/FileCompareControl.xaml.cs`)**:
   - Attached `SourceRow` (`DiffRow`) to `SideBySideRowVm` and `UnifiedRowVm`.
   - Handled `SelectionChanged` on `lst_compare_side_by_side` and `lst_compare_unified` to populate `panel_line_compare` with diff-colored backgrounds and line numbers.
   - Synchronized `DiffTextWrapping` and `sv_line_compare.HorizontalScrollBarVisibility` with `btn_compare_wrap` / `SetLineWrap(bool)`.
