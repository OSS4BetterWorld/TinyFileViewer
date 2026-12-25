# TC_R0029 — Text Sync Editing & Document Center Shift+Open

## Preconditions
- TinyFileViewer is built and running.
- Two or more text files exist (e.g., `fileA.txt` and `fileB.txt`) with multiple lines.

## Scenario 1: Text Sync Editing (View Mode)
1. Open `fileA.txt` and `fileB.txt` as text tabs.
2. Toggle `Text Sync: OFF` (`btn_text_sync`) in the top toolbar to `Text Sync: ON`.
3. In `fileA.txt` (View Mode), select line 5.
4. Switch to `fileB.txt`.
   - **Expected**: Line 5 (or the last line if `fileB.txt` is shorter) is selected and scrolled into view.

## Scenario 2: Text Sync Editing (Edit Mode)
1. With `Text Sync: ON`, enable `Edit Mode` (`btn_edit_mode`) on both `fileA.txt` and `fileB.txt`.
2. In `fileA.txt`, place the caret at line 3, column 6.
3. Switch to `fileB.txt`.
   - **Expected**: Caret is positioned at line 3, column 6 (clamped to line length / last line if shorter) and scrolled into view.

## Scenario 3: Text Sync OFF
1. Toggle `Text Sync: OFF` (`btn_text_sync`).
2. Move selection/caret in `fileA.txt`.
3. Switch to `fileB.txt`.
   - **Expected**: `fileB.txt` selection/caret position does NOT change.

## Scenario 4: Document Center — SHIFT + Open Button
1. Navigate to Document Center (`btn_home`).
2. Hold `SHIFT` and click the `Open` button on a Recent or Pinned document.
   - **Expected**: Document opens in a new tab visible in the tab strip, and the app stays on Document Center.

## Scenario 5: Document Center — SHIFT + Double-Click Item
1. In Document Center, hold `SHIFT` and double-click a Pinned or Recent document row.
   - **Expected**: Document opens in a new tab visible in the tab strip, and the app stays on Document Center.
