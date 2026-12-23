# Test Case: TC_R0014_DataGridHeadersAndCtrlTab

## Requirements
1. Data grid view's column header and row header are darker in dark mode.
2. `Ctrl + Tab` (and `Ctrl + Shift + Tab`) switches between workspaces.

## Steps & Expected Results
### Part 1: Dark Mode DataGrid Headers
1. Switch to Dark theme.
2. Open a CSV file (`CsvViewerControl`) or XLSX file (`XlsxViewerControl`).
3. **Expected**: Both column headers and row headers render with `DataGridHeaderBgBrush` (`#0C0F14`), which is darker than the primary and alternating row backgrounds (`#12151C` / `#1A1F29`).

### Part 2: Ctrl+Tab Workspace Switch
1. Ensure at least two workspaces exist (e.g., `Default Workspace` and `Project Beta`).
2. Press `Ctrl + Tab` anywhere in the main window.
3. **Expected**: Active workspace switches to the next workspace, the workspace picker and Document Center update, and the status bar displays `Switched to workspace '...'`.
4. Press `Ctrl + Shift + Tab`.
5. **Expected**: Active workspace switches back to the previous workspace.
