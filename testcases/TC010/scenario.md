# Test Case TC010: Top Bar Workspace Picker & Redundant Open File Button Removal

## Preconditions
- TinyFileViewer is launched and displaying the Document Center.

## Scenario Steps

### 1. Verify Redundant "Open File" Button Removed from Document Center
1. Inspect the Document Center header (`ctrl_doc_center`).
2. **Expected**:
   - Only the filter input (`txt_dc_filter`) appears on the right side of the Document Center header.
   - No `Open File...` button exists inside the Document Center header.
   - The single `Open File...` button (`btn_open_file`) remains available in the app top bar (`tb_main_header`).

### 2. Verify Workspace Picker Moved to App Top Bar
1. Inspect the app top bar (`tb_main_header`) and the Pinned Document Groups card (`card_pinned_groups`).
2. **Expected**:
   - `WorkspacePickerControl` (`ctrl_workspace_picker`) with `cmb_workspace_selector`, `+` (`btn_ws_new`), `Rename` (`btn_ws_rename`), and `×` (`btn_ws_delete`) is displayed in the app top bar next to `Open File...`.
   - `card_pinned_groups` no longer contains an embedded workspace selector bar.

### 3. Switch Workspace from Top Bar While Viewing Document Center & Open Tabs
1. Create a second workspace (`+`), name it `Client Beta`, and add a pinned group `API Docs`.
2. Switch back to `Default Workspace` via `cmb_workspace_selector` in the app top bar.
3. **Expected**: Document Center immediately updates `sp_group_tabs` and `sp_pinned_files` to show `Default Workspace`'s groups.
4. Open a file tab, switch to `Client Beta` in the top bar while staying on the file tab, and click `Pin` on the tab pill.
5. Switch to Document Center (`btn_home`).
6. **Expected**: The file is pinned to `Client Beta`'s active pinned group.
