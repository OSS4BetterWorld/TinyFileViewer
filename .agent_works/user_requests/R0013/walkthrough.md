# R0013 - Walkthrough

## Summary
Added synchronized line wrap mode (`Wrap`) across Text Viewer, Text Editor, and File Compare:

1. **Text Viewer & Editor (`Presentation/Controls/TextFileViewerControl.xaml(.cs)`)**:
   - Added `btn_text_wrap` (`ToggleButton`, `sc_toggle_btn`) to the View Mode toolbar (`tb_text_actions`).
   - Added `LineTextWrapping` `DependencyProperty` (`TextWrapping.NoWrap` default) bound to `SyntaxHighlightedLineTextBlock.TextWrapping` in `lst_text_virtual`.
   - Implemented `SetLineWrap(bool wrap)` and `ToggleLineWrap()` to synchronize `btn_text_wrap`, `btn_edit_wrap`, `lst_text_virtual` `HorizontalScrollBarVisibility`, `txt_text_editor.TextWrapping`, `txt_text_editor.HorizontalScrollBarVisibility`, and `border_edit_gutter.Visibility`.

2. **File Compare (`Presentation/Controls/FileCompareControl.xaml(.cs)`)**:
   - Added `btn_compare_wrap` (`ToggleButton`, `sc_toggle_btn`) to `tb_compare_options`.
   - Added `DiffTextWrapping` and `DiffTextTrimming` `DependencyProperty` properties bound to `LeftText` and `RightText` in `lst_compare_side_by_side` and `LineText` in `lst_compare_unified`.
   - Implemented `SetLineWrap(bool wrap)` and `ToggleLineWrap()` to switch between `NoWrap + CharacterEllipsis` and `Wrap + None` (plus `lst_compare_unified` horizontal scrollbar visibility).

3. **Keyboard Shortcut (`MainWindow.xaml.cs`)**:
   - Wired `Alt+Z` in `OnWindowPreviewKeyDown` to call `ToggleLineWrap()` on the active `TextFileViewerControl` or `FileCompareControl`.
