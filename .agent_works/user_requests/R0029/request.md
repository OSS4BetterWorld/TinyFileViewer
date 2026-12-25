# R0029 — User Request

## Raw Request
- add Text Sync Editing: sync cursor position between text tabs ( selected line index in viewmode, cursor position in edit mode )
- update Document Center: SHIFT + ( click "Open" button or double click item ) => open document but do not switch to new open tab, stay in Document Center

## Classification & Scope
- **Intent**: Feature enhancement (multi-tab text cursor synchronization + background tab open from Document Center)
- **Layers affected**:
  - `Domain/TextSyncModels.cs` (new)
  - `Application/Services/TextSyncCoordinator.cs` (new)
  - `Presentation/Controls/TextFileViewerControl.xaml.cs`
  - `Presentation/Controls/DocumentCenterControl.xaml.cs`
  - `MainWindow.xaml`
  - `MainWindow.xaml.cs`
  - `tests/TinyFileViewer.Tests/TextSyncCoordinatorTests.cs` (new)
  - `testcases/TC_R0029_TextSyncAndShiftOpen/scenario.md` (new)
