# TC007 — Rename Pinned Document Groups

- **Requirement**: Allow user to rename pinned document groups.
- **Steps**:
  1. Launch `TinyFileViewer` and open the Document Center (`btn_home`).
  2. Create or select a pinned document group in `sp_group_tabs`.
  3. Trigger rename via any of:
     - Clicking `btn_dc_rename_group` ("Rename"),
     - Double-clicking a group tab button in `sp_group_tabs`, or
     - Right-clicking a group tab button and selecting **Rename Group**.
  4. Type a new group name into `txt_rename_group` and press `Enter` (or click away to lose focus).
  5. Verify pressing `Escape` cancels rename without modifying the group name, and whitespace-only names are ignored.
  6. Restart `TinyFileViewer` and verify the renamed group name persists.
- **Expected Result**: The pinned group tab displays the updated name, status bar confirms the rename, and the new name is persisted across restarts.
- **Automated Coverage**: `AppDataStoreTests.PinnedGroups_Rename_PersistsTrimmedNameAndIgnoresWhitespace`.
