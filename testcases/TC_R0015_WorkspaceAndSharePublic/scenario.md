# Test Case: TC_R0015_WorkspaceAndSharePublic

## Requirements
1. Creating and renaming a new workspace updates the workspace dropdown (`cmb_workspace_selector`) immediately with the new workspace name.
2. Sharing a pinned group supports **Share All (Public)** and displays a **check mark** (`✓`) in the Share dropdown for already-shared workspaces and public status.

## Steps & Expected Results
### Part A: New Workspace Name Updates in Dropdown
1. Click `+` (`btn_ws_new`) in the Workspace Picker.
2. Type `Alpha Project` in the inline rename textbox and press `Enter`.
3. **Expected**: The workspace dropdown (`cmb_workspace_selector`) immediately displays `Alpha Project` as the selected item, and opening the dropdown lists `Alpha Project`.

### Part B: Share All (Public) & Check Marks in Share Dropdown
1. In `Default Workspace`, create or select a pinned group `Specs` and pin at least one file.
2. Click **Share** (`btn_dc_share_group`) to open the Share dropdown.
3. Select `Alpha Project` and click **Share**.
4. Click **Share** (`btn_dc_share_group`) again.
   - **Expected**: `Alpha Project` displays a `✓` check mark indicator in the Share dropdown (and is checked in the right-click **Share to Workspace** menu).
5. Check **Share All (Public)** (`chk_share_all_public`) and click **Share**.
   - **Expected**: All workspace checkboxes are checked; status bar confirms the group is shared to all workspaces (Public).
6. Re-open the Share dropdown.
   - **Expected**: **Share All (Public)** and all target workspaces display the `✓` check mark indicator.
7. Create another new workspace `Beta Project`.
   - **Expected**: `Beta Project` automatically includes the `Specs` public pinned group.
