# R0038 — User Request

## Request
update Pinned document right click menu context: add Open Folder => open container folder of this document

## Intent & Scope
- **Intent**: Feature enhancement (small, localized UI + service change)
- **Scope**:
  - `Application/Services/FileLocationService.cs` — pure, testable helper to resolve the containing folder and build/launch the Windows Explorer `ProcessStartInfo`.
  - `Presentation/Controls/DocumentCenterControl.xaml.cs` — add `Open Folder` menu item (`mnu_pinned_open_folder`, `sc_menu_item`) to `BuildPinnedRowContextMenu` and handle click via `OpenContainingFolder`.
  - `tests/TinyFileViewer.Tests/FileLocationServiceTests.cs` — unit tests covering empty path, existing file (`/select`), missing file with existing folder, missing file and folder, launcher exception, and directory path.
  - `testcases/TC_R0038_PinnedOpenFolder/scenario.md` — manual UI verification scenario.
