# Walkthrough R0016: Fix Crash on Context Menu "Compare with..."

## Root Cause
When clicking `"Compare with..."` in a document tab's context menu, `MainWindow.OpenCompareTab` creates a `DocumentTab` with `IsCompare = true` and `FilePath = string.Empty`, then calls `ActivateTab(tab)` -> `RenderTabStrip()`.
`MainWindow.RenderTabStrip()` (`MainWindow.xaml.cs:621`) unconditionally called `_appDataStore.GetFileHighlightColor(tab.FilePath, ...)`, which passed `string.Empty` to `JsonAppDataStore.NormalizePath` (`Path.GetFullPath("")`), throwing `System.ArgumentException: The path is empty. (Parameter 'path')`.

## Changes Made
1. **`MainWindow.xaml.cs`**:
   - Updated `RenderTabStrip()` to skip `_appDataStore.GetFileHighlightColor(...)` when `tab.IsCompare || string.IsNullOrWhiteSpace(tab.FilePath)`.
2. **`Infrastructure/Persistence/JsonAppDataStore.cs`**:
   - Added `if (string.IsNullOrWhiteSpace(filePath)) return null;` guards in `GetFileHighlightColor` and `GetPinnedFileHighlightColor`.
3. **`tests/TinyFileViewer.Tests/AppDataStoreTests.cs`**:
   - Added `HighlightColorLookup_WithEmptyOrWhitespacePath_ReturnsNullWithoutThrowing` (`[Theory]` with `""` and `"   "`).
4. **`testcases/TC_R0016_CompareWithContextMenu/scenario.md`**:
   - Added UI regression test scenario for `"Compare with..."`.

## Verification
- `dotnet build TinyFileViewer.csproj --no-restore`: Succeeded with 0 warnings, 0 errors.
- `dotnet test tests/TinyFileViewer.Tests/TinyFileViewer.Tests.csproj --no-restore`: Passed 132 / 132 tests (0 failed, 0 skipped).
