# Test Case TC008: Workspace Management & Per-Workspace Pinned Groups

## Preconditions
- TinyFileViewer application is launched and displaying the Document Center.
- At least one default workspace (`Default Workspace`) exists with a default pinned group.

## Scenario Steps

### 1. Create a New Workspace
1. Click `+ Workspace` (`btn_dc_new_workspace`) in the Pinned Document Groups card.
2. Observe `cmb_workspace_selector` switches to `txt_rename_workspace` focused and selected.
3. Type `Client Alpha` and press `Enter`.
4. **Expected**:
   - `cmb_workspace_selector` displays `Client Alpha` as the active workspace.
   - Status bar shows `Renamed workspace to 'Client Alpha'`.

### 2. Add Multiple Pinned Groups to the Workspace
1. Enter `Backend` in `txt_new_group_name` and click `+ New Group` (`btn_dc_add_group`).
2. Pin a file to `Backend` using `+ Pin File to Group` (`btn_dc_pin_file`) or `Pin` on a recent file.
3. Enter `Frontend` in `txt_new_group_name` and click `+ New Group` (`btn_dc_add_group`).
4. Pin a different file to `Frontend`.
5. **Expected**:
   - `Client Alpha` workspace shows its own pinned groups (`Pinned Group`, `Backend`, `Frontend`) in `sp_group_tabs`.

### 3. Switch Workspaces & Verify Isolation
1. Select `Default Workspace` in `cmb_workspace_selector`.
2. **Expected**:
   - `sp_group_tabs` updates to show only `Default Workspace`'s pinned groups (does not show `Backend` or `Frontend`).
3. Select `Client Alpha` in `cmb_workspace_selector`.
4. **Expected**:
   - `sp_group_tabs` restores `Client Alpha`'s pinned groups and their pinned files.

### 4. Rename & Delete Workspace
1. Click `Rename` (`btn_dc_rename_workspace`), type `Client Alpha v2`, and press `Enter`.
2. **Expected**: Workspace name updates to `Client Alpha v2` and persists across app restart.
3. Click `Delete` (`btn_dc_delete_workspace`).
4. **Expected**:
   - `Client Alpha v2` is removed and `Default Workspace` becomes active.
   - `btn_dc_delete_workspace` is disabled when only 1 workspace remains.
