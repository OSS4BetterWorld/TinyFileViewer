# Request R0004

## User Request
- allow user to rename pinned groups

## Intent & Working Scope
- **Domain / Application / Infrastructure**:
  - `IAppDataStore.RenamePinnedGroup(string groupId, string newName)` and `JsonAppDataStore.RenamePinnedGroup` already exist.
  - Ensure `JsonAppDataStore.RenamePinnedGroup` only saves when a matching group is found and trimmed name is non-empty.
- **Presentation (`DocumentCenterControl`)**:
  - Add `btn_dc_rename_group` (`Style="{StaticResource sc_btn}"`, `Tag="sc_btn"`) in `DocumentCenterControl.xaml` to trigger renaming the active pinned group.
  - Support inline rename directly in the group tabs strip (`sp_group_tabs`) via `txt_rename_group` (`Style="{StaticResource sc_input}"`, `Tag="sc_input"`):
    - Triggered by clicking `btn_dc_rename_group`, double-clicking a group tab, or selecting "Rename Group" from a group tab's context menu.
    - `Enter` commits the rename; `Escape` cancels; `LostKeyboardFocus` commits if valid or cancels.
    - Updates `StatusChanged` on successful rename.
- **Tests & Testcases**:
  - Add unit tests in `tests/TinyFileViewer.Tests/AppDataStoreTests.cs` for `RenamePinnedGroup` (valid rename with trimming, whitespace rejection, unknown group ID).
  - Add `./testcases/TC007/scenario.md` covering pinned group renaming.
