# R0013 - User Request

## Raw Request
- Text editor /viewer / compare: add line WRAP mode

## Intent & Working Scope
- Add line wrap toggle (`Wrap`) across:
  1. **Text Viewer (`TextFileViewerControl` View Mode)**: Add `btn_text_wrap` toggle button, `LineTextWrapping` dependency property bound to `SyntaxHighlightedLineTextBlock`, and dynamic `HorizontalScrollBarVisibility` (`Disabled` when wrapped, `Auto` when unwrapped).
  2. **Text Editor (`TextFileViewerControl` Edit Mode)**: Keep `btn_edit_wrap` synchronized with View Mode wrap state and disable horizontal scrollbar when wrapped.
  3. **File Compare (`FileCompareControl`)**: Add `btn_compare_wrap` toggle button, `DiffTextWrapping` / `DiffTextTrimming` dependency properties bound to side-by-side (`LeftText`, `RightText`) and unified (`LineText`) diff templates.
  4. **Keyboard Shortcut (`Alt+Z`)**: Toggle line wrap in active `TextFileViewerControl` or `FileCompareControl` from `MainWindow.OnWindowPreviewKeyDown`.
