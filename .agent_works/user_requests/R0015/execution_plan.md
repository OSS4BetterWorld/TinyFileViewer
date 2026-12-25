# R0015 - Execution Plan

1. **Multi-File Compare XAML (`Presentation/Controls/MultiFileCompareControl.xaml`)**
   - Add `btn_multi_compare_wrap` (`Wrap`) and `btn_multi_compare_line_panel` (`Line Compare`, `IsChecked="True"`) to `tb_multi_compare_options`.
   - Add `SelectionChanged="OnMultiRowsSelectionChanged"` to `lst_multi_compare_rows`.
   - Split Row 3 into `grid_multi_compare_body` (Row 0), `splitter_multi_line_compare` (Row 1), and `panel_multi_line_compare` (Row 2) with `sv_multi_line_compare` and `ic_multi_line_compare_rows` displaying one row per file.

2. **Multi-File Compare Code-Behind (`Presentation/Controls/MultiFileCompareControl.xaml.cs`)**
   - Add `DiffTextWrapping` and `DiffTextTrimming` `DependencyProperty` properties and bind them in `BuildMultiRowTemplate`.
   - Add `ToggleLineWrap()` / `SetLineWrap(bool)` syncing `btn_multi_compare_wrap` and `sv_multi_line_compare.HorizontalScrollBarVisibility`.
   - Attach `MultiDiffRow SourceRow` to `MultiRowVm` and populate `ic_multi_line_compare_rows` on selection.

3. **MainWindow Shortcut & Tests**
   - Wire `Alt+Z` for `MultiFileCompareControl` in `MainWindow.xaml.cs`.
   - Add unit tests in `LineWrapModeTests.cs` and testcase `testcases/TC017/scenario.md`.
   - Run `dotnet test` and commit.
