# R0038 — Execution Report

## Request
update Pinned document right click menu context: add Open Folder => open container folder of this document

## Changes
- Added [FileLocationService.cs](file:///d:/DEV/vibelab/TinyFileViewer/Application/Services/FileLocationService.cs) with:
  - `TryBuildOpenFolderStartInfo(...)`: resolves the container folder and builds an `explorer.exe` `ProcessStartInfo` (`/select,"<fullPath>"` when the file exists so the document is highlighted inside its containing folder, falling back to `"<directory>"` when only the folder exists).
  - `OpenContainingFolder(...)`: wraps execution with a `ViewerTelemetry` span (`pinned.open_folder`), supports injectable `launcher`, `fileExists`, and `directoryExists` delegates for testing, and returns `OpenFolderResult`.
- Updated [DocumentCenterControl.xaml.cs](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/DocumentCenterControl.xaml.cs):
  - Added `Open Folder` (`Name = "mnu_pinned_open_folder"`, `Tag = "sc_menu_item"`) right below `Open` in `BuildPinnedRowContextMenu`.
  - Added `OpenContainingFolder(string filePath)` handler to invoke `FileLocationService.OpenContainingFolder` and surface success/error messages through `StatusChanged`.
- Added unit tests in [FileLocationServiceTests.cs](file:///d:/DEV/vibelab/TinyFileViewer/tests/TinyFileViewer.Tests/FileLocationServiceTests.cs) (8 test cases).
- Added manual test scenario in [scenario.md](file:///d:/DEV/vibelab/TinyFileViewer/testcases/TC_R0038_PinnedOpenFolder/scenario.md).

## Verification
- `dotnet build TinyFileViewer.csproj --no-restore`: **Build succeeded** (0 errors, 2 pre-existing `NU1903` warnings on `SQLitePCLRaw.lib.e_sqlite3`).
- `dotnet test tests\TinyFileViewer.Tests\TinyFileViewer.Tests.csproj --no-build --verbosity normal --filter "FullyQualifiedName~FileLocationServiceTests"`: **Passed 8/8** (0 warnings, 0 errors, 0.64s).
