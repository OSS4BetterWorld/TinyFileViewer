# R0015 - User Request

## Raw Request
```
update:
- create new workspace : new workspace name not update in dropbox
- share pinned group: allow share all ( public ), display "check mark" for shared group in share dropdown
```

## Intent & Scope
1. **Fix workspace ComboBox not updating after creating/renaming a workspace**:
   - In `WorkspacePickerControl.xaml.cs`, `OnNewWorkspaceClick` creates a workspace (`"Workspace N"`), calls `Refresh()`, then enters inline rename (`BeginRenameWorkspace()`). When `CommitRenameWorkspace()` renames the workspace in-place, `Refresh()` sets `ItemsSource` with the same `Workspace` object reference, and WPF `ComboBox` (`SelectionBoxItem`) does not refresh `DisplayMemberPath="Name"` because `Workspace` does not notify property changes and `SelectedItem` reference is unchanged.
2. **Enhance Share Pinned Group**:
   - Allow **"Share All (Public)"** in the Share dropdown (and context menu), marking the group as `IsPublic = true`, sharing to all existing workspaces, and automatically copying public groups to newly created workspaces.
   - Display a **check mark** (`✓`) in the Share dropdown (and right-click `Share to Workspace` menu) for workspaces where the group has already been shared (and for `"Share All (Public)"` when `IsPublic` is true).
