# Execution Plan R0016

1. **Fix `MainWindow.RenderTabStrip()`** (`MainWindow.xaml.cs`):
   - Only call `_appDataStore.GetFileHighlightColor(...)` when `!tab.IsCompare && !string.IsNullOrWhiteSpace(tab.FilePath)`.
2. **Harden `JsonAppDataStore`** (`Infrastructure/Persistence/JsonAppDataStore.cs`):
   - Return `null` early in `GetFileHighlightColor` and `GetPinnedFileHighlightColor` when `string.IsNullOrWhiteSpace(filePath)`.
3. **Add Regression Tests & Testcase**:
   - Add unit tests in `tests/TinyFileViewer.Tests/AppDataStoreTests.cs` verifying `GetFileHighlightColor` and `GetPinnedFileHighlightColor` return `null` without throwing for empty/whitespace paths.
   - Add `testcases/TC_R0016_CompareWithContextMenu/scenario.md`.
4. **Verify & Commit**:
   - Run `dotnet test tests/TinyFileViewer.Tests/TinyFileViewer.Tests.csproj --no-restore` and `dotnet build TinyFileViewer.csproj --no-restore`.
   - Save execution summary and walkthrough to `.agent_works/user_requests/R0016/`.
   - Commit all changes per Git rules.
