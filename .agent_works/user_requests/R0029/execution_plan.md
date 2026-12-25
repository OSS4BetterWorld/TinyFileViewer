# R0029 — Execution Plan

## Architecture & Design Patterns
- **Mediator / Coordinator (`TextSyncCoordinator`)**: Centralizes cursor synchronization state (`IsEnabled`, `LastPosition`, re-entrancy guard) in `Application/Services` so `TextFileViewerControl` tabs stay decoupled from each other and never loop infinitely.
- **Pure Mapping Helpers**: Line/column-to-caret clamping math lives in static methods on `TextSyncCoordinator` so edge cases (LF/CRLF, empty files, shorter target files, view↔edit mode transitions) are unit-testable without WPF.
- **Explicit Event Payload (`OpenFileRequestEventArgs`)**: `DocumentCenterControl` raises `OpenFileRequested` with `FilePath` and `ActivateTab`, keeping Document Center decoupled from `MainWindow` tab management.

## Tasks
1. **T0001**: Create `Domain/TextSyncModels.cs` and `Application/Services/TextSyncCoordinator.cs`.
2. **T0002**: Add `CursorPositionChanged`, `GetCurrentCursorPosition`, and `ApplySyncedCursorPosition` to `TextFileViewerControl.xaml.cs`.
3. **T0003**: Add `btn_text_sync` toggle to `MainWindow.xaml` and wire `TextSyncCoordinator` in `MainWindow.xaml.cs`.
4. **T0004**: Update `DocumentCenterControl.xaml.cs` and `MainWindow.xaml.cs` so `SHIFT + Open` or `SHIFT + Double-Click` opens a file in a background tab and stays in Document Center.
5. **T0005**: Add unit tests (`TextSyncCoordinatorTests.cs`) and testcase doc (`TC_R0029_TextSyncAndShiftOpen/scenario.md`), build and run full test suite.
6. **T0006**: Write execution report/walkthrough and commit all changes.
