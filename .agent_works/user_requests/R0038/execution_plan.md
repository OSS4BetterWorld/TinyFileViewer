# R0038 — Execution Plan

1. Create `Application/Services/FileLocationService.cs` with testable `TryBuildOpenFolderStartInfo` and `OpenContainingFolder` (plus `ViewerTelemetry` span).
2. Add `Open Folder` (`Name = "mnu_pinned_open_folder"`, `Tag = "sc_menu_item"`) right below `Open` in `DocumentCenterControl.BuildPinnedRowContextMenu`, wired to `OpenContainingFolder` reporting status via `StatusChanged`.
3. Add xUnit tests in `tests/TinyFileViewer.Tests/FileLocationServiceTests.cs` and manual scenario in `testcases/TC_R0038_PinnedOpenFolder/scenario.md`.
4. Build `TinyFileViewer.csproj` and run `FileLocationServiceTests`.
5. Record R0038 summary/walkthrough/report and commit all changes cleanly.
