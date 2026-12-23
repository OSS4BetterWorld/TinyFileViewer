# Execution Plan - R0014

1. **Darker DataGrid Column & Row Headers in Dark Mode**:
   - Add `DataGridHeaderBgColor` and `DataGridHeaderBgBrush` to `DarkTheme.xaml` (`#0C0F14`, darker than `BgPrimaryColor` `#12151C` and `BgSecondaryColor` `#1A1F29`) and `LightTheme.xaml` (`#F1F5F9`).
   - Add `sc_datagrid_column_header` and `sc_datagrid_row_header` styles in `ComponentStyles.xaml` using `{DynamicResource DataGridHeaderBgBrush}` and wire them into `sc_datagrid_virtual` so both `CsvViewerControl` and `XlsxViewerControl` use them.
   - Update `CsvViewerControl.xaml` to inherit `sc_datagrid_column_header` / `sc_datagrid_row_header` (keeping `RowNumber` content binding on row header).
2. **Ctrl+Tab Workspace Switching**:
   - Add `CycleWorkspace(bool forward = true)` to `WorkspacePickerControl` to cycle through `_appData.State.Workspaces` (wrapping around), call `SetActiveWorkspace`, refresh the picker, and raise `ActiveWorkspaceChanged` and `StatusChanged`.
   - Handle `Key.Tab` with `ModifierKeys.Control` (and `ModifierKeys.Shift` for reverse) in `MainWindow.OnWindowPreviewKeyDown`, setting `e.Handled = true`.
3. **Tests & Verification**:
   - Add theme brush verification in `ImageAndThemeTests.cs` to ensure `DataGridHeaderBgBrush` is defined in both Dark and Light themes and is darker than `BgPrimaryBrush` in Dark theme.
   - Add testcase `testcases/TC_R0014_DataGridHeadersAndCtrlTab/scenario.md`.
   - Run `dotnet test` and commit changes.
