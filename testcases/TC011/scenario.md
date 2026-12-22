# Test Case TC011 — Switch to Edit Mode (Text, Code, Markdown, CSV)

## Objective
Verify that users can toggle Edit Mode (`btn_edit_mode` / `Ctrl+E`) on text-based documents, edit content, use Find & Replace and Word Wrap, preview live Markdown, save with encoding/line-ending preservation, and receive unsaved-changes protection.

## Preconditions
- TinyFileViewer is built and launched.
- Sample files exist: `sample.txt` (UTF-8 LF), `sample.cs`, `sample.md`, and `sample.csv`.

## Steps
1. Open `sample.txt` (View Mode). Verify `btn_edit_mode` becomes enabled and shows `Edit Mode: OFF`.
2. Click `btn_edit_mode` (or press `Ctrl+E`).
   - **Expected**: Switches to Edit Mode (`Edit Mode: ON`), shows `tb_text_edit_actions`, synced line-number gutter, and encoding/EOL badge (`UTF-8 | LF`).
3. Edit text, toggle `Wrap`, and run `Find` + `Replace All`.
   - **Expected**: Tab pill shows dirty indicator `● sample.txt`, window title shows `* sample.txt`, and Undo/Redo work.
4. Press `Ctrl+S` (or click `Save`).
   - **Expected**: File is atomically saved preserving UTF-8 (no BOM) and LF line endings; dirty indicator clears.
5. Switch back to View Mode (`Ctrl+E`).
   - **Expected**: Virtualized viewer reflects updated lines immediately.
6. Open `sample.md`, toggle Edit Mode, keep `Split Preview` ON, and type a new `# Heading`.
   - **Expected**: Live rendered preview on the right updates automatically after typing stops.
7. Open `sample.csv`, toggle Edit Mode, modify a cell, save, and switch back to View Mode.
   - **Expected**: Virtualized `DataGrid` reflects the updated cell value.
8. Make an unsaved edit and click tab close `×`.
   - **Expected**: Prompt asks Save / Discard / Cancel; choosing Cancel keeps tab open and unsaved edits intact.
