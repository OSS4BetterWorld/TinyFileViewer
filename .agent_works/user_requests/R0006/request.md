# Request R0006

## User Prompt
- allow user to set color highlight for pinned file
- remove redandant button "Open File" in Document Center
- move Workspace picker to app top bar

## Intent Classification
- **Type**: Feature Enhancement & UI Refactoring
- **Scope**:
  1. **Domain & Persistence**: Add optional per-pinned-file highlight color storage (`FileHighlightColors`) inside `PinnedDocumentGroup`, palette/hex normalization helper, and `IAppDataStore` / `JsonAppDataStore` APIs with full backward compatibility and cleanup on unpin.
  2. **Presentation (Document Center)**:
     - Remove redundant `btn_dc_open_file` ("Open File...") button and its dead `BrowseOpenFileRequested` event since the app top bar already provides `btn_open_file`.
     - Add color highlight rendering (tinted background + left accent bar + colored border) and a themed color picker popup (preset colors, custom hex input, clear action) + row context menu for every pinned file.
  3. **Presentation (App Top Bar)**:
     - Extract a reusable `WorkspacePickerControl` (`Presentation/Controls/WorkspacePickerControl.xaml/.cs`) and place it in `MainWindow.xaml`'s top header toolbar (`tb_main_header`), removing the workspace bar from `DocumentCenterControl`.
     - Keep `DocumentCenterControl` and the tab-strip `Pin` button synchronized when the active workspace changes.
  4. **Testing & Documentation**: Add unit tests in `AppDataStoreTests.cs`, document test scenarios in `testcases/TC009` and `testcases/TC010`, verify build & test suite, and commit cleanly.
