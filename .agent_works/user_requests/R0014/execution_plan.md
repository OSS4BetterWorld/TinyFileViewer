# R0014 - Execution Plan

1. **Line Compare Viewer Panel XAML (`Presentation/Controls/FileCompareControl.xaml`)**
   - Add `btn_compare_line_panel` (`ToggleButton`, `sc_toggle_btn`) in `tb_compare_options` to toggle the bottom Line Compare Viewer panel.
   - Split `grid_compare_body` into main compare area (Row 0), `GridSplitter` (`splitter_line_compare`, Row 1), and bottom `panel_line_compare` (`Border`, Row 2).
   - Inside `panel_line_compare`, render header (`Line Compare Viewer`, metadata label, close button `btn_line_compare_close`) and a `ScrollViewer` (`sv_line_compare`) with two stacked rows: Left line (`txt_line_compare_left`) and Right line (`txt_line_compare_right`), bound to `DiffTextWrapping`.

2. **Selection & Wrap Synchronization (`Presentation/Controls/FileCompareControl.xaml.cs`)**
   - Handle `SelectionChanged` on `lst_compare_side_by_side` and `lst_compare_unified` to update `panel_line_compare` with the selected `SideBySideRowVm` or `UnifiedRowVm`.
   - Store `DiffLineKind` and line numbers on `SideBySideRowVm` / `UnifiedRowVm` so `panel_line_compare` displays accurate status, line numbers, and diff-colored row backgrounds.
   - Synchronize `sv_line_compare.HorizontalScrollBarVisibility` in `SetLineWrap(bool wrap)`.

3. **Tests, Testcase & Verification**
   - Add unit tests verifying `FileCompareControl` line wrap toggling and Line Compare Viewer panel population when a diff row is selected.
   - Add `testcases/TC016/scenario.md`.
   - Run `dotnet test` and commit `FileCompareControl` + test/doc changes.
