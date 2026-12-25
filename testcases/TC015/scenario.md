# TC015 — Line Wrap Mode in Text Viewer, Text Editor, and File Compare

## Preconditions
- `TinyFileViewer` is launched.
- Prepare two text files containing very long lines (exceeding the window width).

## Steps & Expected Results
1. **Text Viewer Line Wrap (`btn_text_wrap` / `Alt+Z`)**:
   - Open a text/code file with long lines.
   - Click `Wrap` (`btn_text_wrap`) in the view toolbar (or press `Alt+Z`).
   - **Expected**:
     - Long lines wrap cleanly within the viewport width without horizontal scrollbar.
     - Status bar displays `Word Wrap: ON`.
   - Click `Wrap` again (or press `Alt+Z`).
   - **Expected**: Lines return to single-line `NoWrap` with horizontal scrolling (`Word Wrap: OFF`).
2. **Text Editor Line Wrap Sync (`btn_edit_wrap`)**:
   - Toggle Edit Mode (`Ctrl+E`) and verify `btn_edit_wrap` matches the current wrap state.
   - Toggle `Wrap` (`btn_edit_wrap` or `Alt+Z`).
   - **Expected**: `txt_text_editor` wraps/unwraps lines, gutter visibility updates, and returning to View Mode preserves the wrap state.
3. **File Compare Line Wrap (`btn_compare_wrap` / `Alt+Z`)**:
   - Open a File Compare tab comparing two files with long lines.
   - Click `Wrap` (`btn_compare_wrap`) or press `Alt+Z`.
   - **Expected**:
     - Both Side-by-Side (`LeftText`, `RightText`) and Unified (`LineText`) diff views wrap long lines instead of truncating with `...`.
     - Toggling `Wrap` off restores `NoWrap` + `CharacterEllipsis`.
