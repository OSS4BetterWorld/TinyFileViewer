# TC_R0028_TextAttentionLines — Text Viewer Attention Lines

## Requirements Covered
1. Allow user to set `AttentionLines` per file name so attention lines are automatically highlighted and compared across files with the same name.
2. `Shift+V`: copy attention lines from source file and **Paste** (overwrite) into the current view file by source 1-based line index.
3. `Shift+I`: copy attention lines from source file and **Insert** into the current view file by source 1-based line index.

## Preconditions
- Two files with the same name exist in different folders (e.g., `src/config.ini` and `tgt/config.ini`).
- Both files have at least 5 lines with some matching and some differing lines.

## Steps
1. Open `src/config.ini` in TinyFileViewer.
2. Click **Attention Lines** (or right-click → **Configure Attention Lines...**).
3. Enter `2, 4` and click **Use Current File as Source**, then **Save**.
   - **Expected**: Lines 2 and 4 are highlighted with the neutral/source attention highlight and left border. Status badge shows `Attn: 2 (Source)`.
4. Open `tgt/config.ini`.
   - **Expected**: Attention lines `2, 4` are automatically highlighted and compared against `src/config.ini`.
     - Matching lines use green (`AttentionLineMatchBgBrush`).
     - Differing lines use red (`AttentionLineDiffBgBrush`).
     - Status badge displays match/diff counts.
5. In `tgt/config.ini` (View Mode, focus on the line list), press **`Shift+V`**.
   - **Expected**: Lines 2 and 4 in `tgt/config.ini` are overwritten with the exact content of lines 2 and 4 from `src/config.ini`. View refreshes and badge updates to `Attn: 2/2 match`.
6. Restore a difference in `tgt/config.ini` (or open a different copy) and press **`Shift+I`**.
   - **Expected**: Lines 2 and 4 from `src/config.ini` are inserted into `tgt/config.ini` at 1-based line indices 2 and 4, shifting existing lines downward while keeping both inserted lines at their exact source indices.
7. Focus the search box (`F3`) and type uppercase `V` and `I` (`Shift+V`, `Shift+I`).
   - **Expected**: Uppercase `V` and `I` are typed normally into the search box; AttentionLines Paste/Insert is NOT triggered.
