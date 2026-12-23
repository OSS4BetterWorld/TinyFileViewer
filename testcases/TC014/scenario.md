# TC014 — Compare Two Files (Text, Image, and Binary Metadata)

## Preconditions
- `TinyFileViewer` is launched.
- Prepare two text/code files with differing lines (additions, deletions, and modifications), two image files, and two binary files.

## Steps & Expected Results
1. **Open Compare Tab via Toolbar or Shortcut (`Ctrl+D`)**:
   - Click `Compare...` (`btn_compare_files`) in the main header toolbar (or press `Ctrl+D`).
   - **Expected**: A new `Compare Files` tab opens with `COMPARE` badge, Left/Right file selectors (`cmb_compare_left`, `cmb_compare_right`), `Browse...` buttons, and `Swap` (`btn_compare_swap`).
2. **Side-by-Side Text Diff & Options**:
   - Select or drag & drop the two text/code files onto Left and Right.
   - **Expected**:
     - Side-by-side diff renders with line numbers and color-coded `Added`, `Removed`, and `Modified` rows.
     - Summary badge (`lbl_compare_summary`) shows `+X  -Y  ~Z` (or `Identical (0 diffs)` when equal).
     - Toggle `Ignore Whitespace`, `Ignore Case`, and `Only Diffs` and verify the diff updates accordingly.
3. **Unified View & Hunk Navigation (`F7` / `Shift+F7`)**:
   - Toggle `View: Side-by-Side` (`btn_compare_view_mode`) to switch to `View: Unified`.
   - Click `Next ▶` / `◀ Prev` (or press `F7` / `Shift+F7`).
   - **Expected**: Selection and scroll position jump to each diff hunk and update `lbl_compare_hunk_pos` (`1 / N`, etc.).
4. **Compare from Tab Context Menu & Document Center**:
   - Right-click an open document tab and choose `Compare with...` (or `Compare with <Active Tab>`).
   - In Document Center, check 2 pinned files and click `Compare (2)` (`btn_dc_compare_selected`).
   - **Expected**: Opens a Compare tab pre-populated with the selected files.
5. **Image & Binary Metadata Comparison**:
   - Select two image files in Compare mode -> **Expected**: Side-by-side image preview with dimensions, file sizes, and byte-identical status.
   - Select two binary files -> **Expected**: Metadata comparison card showing file sizes, timestamps, and SHA-256 hashes.
