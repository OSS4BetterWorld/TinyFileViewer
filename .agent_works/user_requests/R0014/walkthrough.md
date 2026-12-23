# Walkthrough - R0014: Darker DataGrid Headers & Ctrl+Tab Workspace Switch

## Changes Made
1. **Darker DataGrid Column & Row Headers in Dark Mode**:
   - Added `DataGridHeaderBgColor` and `DataGridHeaderBgBrush` to `Presentation/Themes/DarkTheme.xaml` (`#0C0F14`, darker than `BgPrimaryColor` `#12151C` and `BgSecondaryColor` `#1A1F29`) and `Presentation/Themes/LightTheme.xaml` (`#F1F5F9`).
   - Added shared styles `sc_datagrid_column_header` and `sc_datagrid_row_header` in `Presentation/Themes/ComponentStyles.xaml` referencing `{DynamicResource DataGridHeaderBgBrush}` and attached them to `sc_datagrid_virtual` so both `CsvViewerControl` and `XlsxViewerControl` use them.
   - Updated `Presentation/Controls/CsvViewerControl.xaml` to base its `ColumnHeaderStyle` and `RowHeaderStyle` on `sc_datagrid_column_header` and `sc_datagrid_row_header`.
2. **Ctrl+Tab Workspace Switching**:
   - Added `CycleWorkspace(bool forward = true)` to `Presentation/Controls/WorkspacePickerControl.xaml.cs` to cycle through workspaces and trigger `ActiveWorkspaceChanged` and `StatusChanged`.
   - Handled `Key.Tab` with `ModifierKeys.Control` (and `ModifierKeys.Shift` for reverse direction) in `MainWindow.OnWindowPreviewKeyDown`.
3. **Tests**:
   - Added `DarkAndLightThemes_DefineDataGridHeaderBgColor_AndDarkIsDarkerThanBgPrimary` in `tests/TinyFileViewer.Tests/ImageAndThemeTests.cs`.
   - Added `testcases/TC_R0014_DataGridHeadersAndCtrlTab/scenario.md`.
