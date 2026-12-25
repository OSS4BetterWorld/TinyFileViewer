# R0013 - Execution Plan

1. **Text Viewer & Editor Line Wrap (`TextFileViewerControl.xaml(.cs)`)**
   - Add `LineTextWrapping` `DependencyProperty` (`TextWrapping.NoWrap` default) on `TextFileViewerControl` and bind `SyntaxHighlightedLineTextBlock.TextWrapping` to it.
   - Add `btn_text_wrap` (`ToggleButton`, `sc_toggle_btn`) in `tb_text_actions`.
   - Implement `SetLineWrap(bool wrap)` / `ToggleLineWrap()` to update `LineTextWrapping`, `lst_text_virtual` `HorizontalScrollBarVisibility`, `txt_text_editor.TextWrapping`, `txt_text_editor.HorizontalScrollBarVisibility`, `border_edit_gutter.Visibility`, and keep `btn_text_wrap` and `btn_edit_wrap` synchronized.

2. **File Compare Line Wrap (`FileCompareControl.xaml(.cs)`)**
   - Add `DiffTextWrapping` and `DiffTextTrimming` `DependencyProperty` properties on `FileCompareControl`.
   - Add `btn_compare_wrap` (`ToggleButton`, `sc_toggle_btn`) in `tb_compare_options`.
   - Bind `TextWrapping` and `TextTrimming` on side-by-side and unified diff line `TextBlock`s, and update `lst_compare_unified` `HorizontalScrollBarVisibility`.
   - Expose `ToggleLineWrap()` on `FileCompareControl`.

3. **Shortcut Integration (`MainWindow.xaml.cs`)**
   - Handle `Alt+Z` (`e.Key == Key.System && e.SystemKey == Key.Z`) in `OnWindowPreviewKeyDown` to call `ToggleLineWrap()` on active `TextFileViewerControl` or `FileCompareControl`.

4. **Tests, Testcase & Verification**
   - Add unit/control tests for line wrap state toggling on `TextFileViewerControl` and `FileCompareControl`.
   - Add `testcases/TC015/scenario.md`.
   - Run `dotnet test` and commit all changes.
