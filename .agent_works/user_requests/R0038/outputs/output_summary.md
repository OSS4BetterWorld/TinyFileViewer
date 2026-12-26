# R0038 — Output Summary

- Built `TinyFileViewer.csproj`: 0 errors, 2 pre-existing `NU1903` warnings.
- Ran `FileLocationServiceTests`: 8 passed, 0 failed.
  - `OpenContainingFolder_RejectsEmptyPath` (null, "", "   ")
  - `OpenContainingFolder_ExistingFile_SelectsFileInExplorer`
  - `OpenContainingFolder_MissingFileWithExistingFolder_OpensFolder`
  - `OpenContainingFolder_MissingFileAndFolder_ReturnsError`
  - `OpenContainingFolder_LauncherThrows_ReturnsFailure`
  - `OpenContainingFolder_ExistingDirectoryPath_OpensDirectory`
