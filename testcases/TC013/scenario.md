# TC013 — Text File Search (F3), Match Highlighting, and Result Navigation (F5)

## Preconditions
- `TinyFileViewer` is launched.
- Open a multi-line text or source code file containing repeated words (e.g., `return`, `error`, or `value`) across multiple lines and multiple occurrences on the same line.

## Steps & Expected Results
1. **Activate Search (`F3`)**:
   - Press `F3` anywhere in the window.
   - **Expected**: Focus moves to `txt_text_search` in the text viewer toolbar and any existing text is selected.
2. **Enter Query & Verify Match Highlighting**:
   - Type a query that appears multiple times (including multiple times on the same line).
   - **Expected**:
     - All matched occurrences in visible lines are highlighted with `SearchMatchBgBrush` while preserving syntax foreground colors.
     - The match counter badge (`badge_text_search_count`) displays the total match count and the clear button (`btn_text_search_clear`) becomes visible.
     - Status bar displays the total match count and prompts `press F5 to navigate`.
3. **Navigate Results (`F5` / `Shift+F5`)**:
   - Press `F5` repeatedly.
   - **Expected**:
     - Each press advances to the next individual match (including multiple matches on the same line), scrolling the line into view and selecting it.
     - The active match is highlighted with `SearchCurrentMatchBgBrush` and `SearchCurrentMatchFgBrush`.
     - Match counter updates (`1/N`, `2/N`, ...) and wraps around from `N/N` back to `1/N`.
     - Status bar displays `Match X of N for '<query>' (Line L, Col C)`.
   - Press `Shift+F5`.
   - **Expected**: Navigates backward to the previous match with wrap-around.
4. **Match Case & Clear (`Esc`)**:
   - Toggle `Aa` (`chk_text_match_case`) and verify case-sensitive filtering updates match count and highlights.
   - Press `Esc` in `txt_text_search` (or click `✕`).
   - **Expected**: Search query, highlights, and match counter are cleared.
5. **Edit Mode (`Ctrl+E` + `F3` / `F5`)**:
   - Switch to Edit Mode (`Ctrl+E`), press `F3` to focus `txt_edit_find`, enter a query, and press `F5` / `Shift+F5`.
   - **Expected**: Navigates forward/backward through matches in `txt_text_editor` and selects the matched text.
