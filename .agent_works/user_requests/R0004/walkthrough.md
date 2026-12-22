# Walkthrough — R0004: Rename Pinned Document Groups

## How to Rename a Pinned Group
In the **Document Center** (`Pinned Document Groups` card), you can rename any pinned group in three ways:
1. Select the group tab and click **Rename** (`btn_dc_rename_group`) in the card header.
2. **Double-click** any group tab in `sp_group_tabs`.
3. **Right-click** any group tab and choose **Rename Group** from the context menu.

## Inline Edit Behavior
- An inline `TextBox` (`txt_rename_group`, `sc_input`) replaces the group tab with the current name selected.
- Press **Enter** or click outside (`LostKeyboardFocus`) to save the trimmed name via `IAppDataStore.RenamePinnedGroup`.
- Press **Escape** to cancel without saving. Empty or whitespace-only names are ignored.
