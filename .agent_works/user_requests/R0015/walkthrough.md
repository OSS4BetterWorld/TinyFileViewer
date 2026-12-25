# R0015 - Walkthrough

## Summary
Applied **Line Wrap** and the bottom **Line Compare Viewer** panel to `MultiFileCompareControl` ("Compare all" view):

1. **Line Wrap (`Presentation/Controls/MultiFileCompareControl.xaml(.cs)`)**:
   - Added `btn_multi_compare_wrap` (`Wrap`) toggle button in `tb_multi_compare_options`.
   - Added `DiffTextWrapping` and `DiffTextTrimming` `DependencyProperty` properties, bound in `BuildMultiRowTemplate` and `panel_multi_line_compare`.
   - Wired `Alt+Z` in `MainWindow.xaml.cs` to call `MultiFileCompareControl.ToggleLineWrap()`.

2. **Bottom Line Compare Viewer Panel (`panel_multi_line_compare`)**:
   - Added `btn_multi_compare_line_panel` (`Line Compare`, enabled by default), `splitter_multi_line_compare`, and `panel_multi_line_compare` at the bottom of `MultiFileCompareControl`.
   - Selecting any row in `lst_multi_compare_rows` populates `ic_multi_line_compare_rows` with one full-width row per compared file, showing file name, line number, diff status metadata, and diff-colored background.
