# TC_R0034: Checklists (Workspace Default, Group Custom, Multiple & Copy)

## Preconditions
- TinyFileViewer is running and displaying the **Document Center**.
- Active workspace has at least two Pinned Groups (e.g., `Group A` and `Group B`).

## Scenarios & Steps

### 1. Define Workspace Checklists & Default Behavior
1. Click `Checklists...` in the Document Center header (or right-click a Pinned Group tab → `Workspace Checklists...`).
   - Expected: `Workspace Checklists` dialog opens for the active workspace.
2. Enter `"QA Checks"` and click `+ Add`. Add items `"Lint"` and `"Run Tests"`.
   - Expected: `"QA Checks"` shows the `DEFAULT` badge automatically (first checklist is default).
   - Expected: Both `Group A` and `Group B` receive `"QA Checks"` with `DoneStatus = false` for each item.
3. Add a second workspace checklist `"Release"` with item `"Tag Version"`.
   - Expected: `"QA Checks"` remains `DEFAULT`; `"Release"` is not yet applied to groups.
4. Select `"Release"` and click `Set as Default`.
   - Expected: `"Release"` displays the `DEFAULT` badge and is applied to both `Group A` and `Group B` alongside `"QA Checks"`.

### 2. Toggle DoneStatus Independently per Pinned Group
1. Close the dialog and select `Group A`.
   - Expected: The `Checklists` panel expands at the bottom of the Pinned Document Groups card showing tabs for `"QA Checks"` and `"Release"`.
2. Check `"Lint"` in `Group A`.
   - Expected: `"Lint"` is highlighted in green (`ChecklistDoneBgBrush` / `ChecklistDoneBorderBrush` / `ChecklistDoneFgBrush`), becomes struck through, and progress updates (e.g., `1/2 done`).
3. Switch to `Group B`.
   - Expected: `"Lint"` in `Group B` remains unchecked (`0/2 done`).

### 3. Workspace Default Sync Preserves DoneStatus
1. Re-open `Checklists...`, select `"QA Checks"`, set it back as default, rename `"Lint"` to `"Lint & Format"`, and add `"Docs"`.
2. Close and inspect `Group A`.
   - Expected: `"Lint & Format"` stays checked (`DoneStatus = true`), `"Docs"` appears unchecked (`DoneStatus = false`).

### 4. Custom & Multiple Checklists per Pinned Group
1. On `Group A`, click `+ New Checklist` inside the `Checklists` panel. Name it `"Custom Review"`.
2. Add items `"Check logs"` and `"Verify screenshots"`.
   - Expected: `Group A` displays multiple checklist tabs (`QA Checks`, `Release`, `Custom Review`), and switching between them shows each checklist's items and progress.

### 5. Copy Checklist from One Pinned Group to Another
1. With `"Custom Review"` active on `Group A`, mark `"Check logs"` as done and click `Copy to...`.
2. Select `Group B` in `Copy Checklist to Pinned Group` dialog.
   - Case A: Leave `Reset DoneStatus to false on copy` unchecked and click `Copy Checklist`.
     - Expected: `Group B` receives an independent copy of `"Custom Review"` with `"Check logs"` still checked.
   - Case B: Repeat with `Reset DoneStatus to false on copy` checked.
     - Expected: `Group B` receives a copy with all items unchecked (`DoneStatus = false`).
3. Toggle an item in `Group B`'s copy.
   - Expected: `Group A`'s original checklist is unaffected.

### 6. New Pinned Group Receives Workspace Default Checklist
1. Create a new Pinned Group `"Group C"`.
   - Expected: `"Group C"` automatically includes the workspace's active default checklist.

### 7. Persistence Across Restart
1. Close and relaunch TinyFileViewer.
   - Expected: All workspace checklists, default checklist configuration, group custom checklists, copied checklists, and `DoneStatus` values are preserved.

### 8. Switch Checklist View Modes (List vs Columns)
1. Open a checklist with 4+ items (in Document Center `Checklists` panel or `Workspace Checklists` dialog).
   - Expected: Defaults to `List` mode (single vertical column).
2. Click `Cols`.
   - Expected: Items split evenly into **2 columns** by default (`cmb_gc_columns` / `cmb_ws_cl_columns` appears showing `2`).
3. Change column count selector from `2` to `3`.
   - Expected: Items re-flow across 3 equal-width columns.
4. Click `List`.
   - Expected: Items return to single-column list mode.
5. Switch back to `Cols` (2 columns) and restart TinyFileViewer.
   - Expected: Chosen view mode and column count are persisted per checklist.

### 9. Auto Switch to Columns Mode
1. Leave `Auto` enabled (default for new checklists) and add 8+ short items (e.g., `"Step 1"` .. `"Step 8"`) until total list height exceeds the checklist scroll height (`155px` in the Document Center panel).
   - Expected: Automatically switches to **2 columns** (`Columns` mode) when items fit inside a column width.
2. Add a very long single-line item whose width exceeds half the viewport width.
   - Expected: Automatically falls back to **List** mode so items remain easy to read.
3. Click `List` or `Cols` manually to override `Auto`.
   - Expected: Stays pinned to the chosen mode regardless of item count or width; clicking `Auto` re-enables automatic switching.

### 10. Copy Checklists Across Workspaces and Pinned Groups
1. Open `Checklists...` (`Workspace Checklists`), select a workspace checklist, and click `Copy to...`.
   - Expected: Dialog lists both `Workspace: <OtherWorkspace>` and `Group: <GroupName>` / `Group: <OtherWorkspace> / <GroupName>`.
2. Copy to another Workspace (empty of checklists).
   - Expected: Target Workspace receives an independent clone, and because it is its first checklist, it becomes its default and applies to all its Pinned Groups.
3. Copy a Workspace checklist to a Pinned Group.
   - Expected: Target Pinned Group receives an independent custom checklist (`SourceWorkspaceChecklistId == null`).
4. In the Document Center `Checklists` panel on a Pinned Group, click `Copy to...`.
   - Expected: Dialog lists `Workspace: <Name>` (current and other workspaces) and other `Group: ...` targets. Copying to a Workspace creates a new Workspace checklist template there.
