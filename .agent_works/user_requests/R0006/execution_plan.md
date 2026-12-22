# Execution Plan — R0006

## Architecture & Design Decisions
1. **Clean Architecture & Separation of Concerns**:
   - **Domain**:
     - `PinnedFileHighlightPalette` provides preset color options (Amber, Emerald, Blue, Rose, Violet, Cyan, Pink) and pure `NormalizeHex(string?)` validation/normalization (`#RGB` / `#RRGGBB` -> `#RRGGBB`).
     - `PinnedDocumentGroup.FileHighlightColors` (`Dictionary<string, string>`, `StringComparer.OrdinalIgnoreCase`) stores highlight hex colors per pinned file path within each group, preserving full backward compatibility with `FilePaths` in existing `appdata.json`.
   - **Application**:
     - Extend `IAppDataStore` with `GetPinnedFileHighlightColor` and `SetPinnedFileHighlightColor` overloads (active workspace and explicit workspace ID).
   - **Infrastructure**:
     - Implement highlight color get/set in `JsonAppDataStore`, normalize comparer on `Load()`, validate hex strings, remove entry when cleared or when `UnpinFileFromGroup` removes the file.
   - **Presentation**:
     - Extract `WorkspacePickerControl` (`sc_workspace_picker`) so workspace switching/creation/renaming/deletion is cleanly encapsulated and placed in `MainWindow.xaml` top bar (`tb_main_header`).
     - Remove redundant `btn_dc_open_file` and `BrowseOpenFileRequested` from `DocumentCenterControl` and `MainWindow`.
     - Render pinned file highlights in `DocumentCenterControl` with translucent fill + colored left accent border (compatible with Dark & Light themes) and a themed swatch picker `Popup` + right-click `ContextMenu`.
     - Fix `MainWindow` tab-strip `Pin` button fallback to use `_appDataStore.GetActiveWorkspace().PinnedGroups` instead of legacy `State.PinnedGroups`.

## Steps
1. **T0001**: Implement Domain & Persistence support for pinned file highlight colors.
2. **T0002**: Extract `WorkspacePickerControl` and move Workspace picker to `MainWindow` top bar.
3. **T0003**: Remove redundant "Open File" button and add pinned file color highlight UI in `DocumentCenterControl`.
4. **T0004**: Add unit tests, test scenario documents, run build & tests, write reports, and commit.
