# Walkthrough R0017: Sort Pinned Document Group by Type

## Changes Made
1. **Domain** ([AppDataModels.cs](file:///d:/DEV/vibelab/TinyFileViewer/Domain/AppDataModels.cs)):
   - Added `PinnedSortMode` (`Default`, `TypeAsc`, `TypeDesc`) and `SortMode` property on `PinnedDocumentGroup`.
2. **Application** ([PinnedDocumentSorter.cs](file:///d:/DEV/vibelab/TinyFileViewer/Application/Services/PinnedDocumentSorter.cs), [CoreInterfaces.cs](file:///d:/DEV/vibelab/TinyFileViewer/Application/Interfaces/CoreInterfaces.cs)):
   - Added `PinnedDocumentSorter.Sort(...)` to sort pinned file paths by `FileKind` (via `IFileTypeDetector`), then file extension, file name, and full path.
   - Added `SetPinnedGroupSortMode` to `IAppDataStore`.
3. **Infrastructure** ([JsonAppDataStore.cs](file:///d:/DEV/vibelab/TinyFileViewer/Infrastructure/Persistence/JsonAppDataStore.cs)):
   - Implemented `SetPinnedGroupSortMode` with persistence to `appdata.json`.
4. **Presentation** ([DocumentCenterControl.xaml](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/DocumentCenterControl.xaml), [DocumentCenterControl.xaml.cs](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/DocumentCenterControl.xaml.cs)):
   - Added `Sort:` dropdown (`cmb_dc_pinned_sort`, `sc_combo`) with `Default`, `Type (A → Z)`, and `Type (Z → A)`.
   - Synced the dropdown with the active group's `SortMode`, sorted rows in `RenderPinnedFiles()`, and respected sort order in `OnOpenGroupAsTabsClick()`.
5. **Tests & Testcase**:
   - Added [PinnedDocumentSorterTests.cs](file:///d:/DEV/vibelab/TinyFileViewer/tests/TinyFileViewer.Tests/PinnedDocumentSorterTests.cs) (3 tests) and `SetPinnedGroupSortMode_PersistsAcrossReload` in [AppDataStoreTests.cs](file:///d:/DEV/vibelab/TinyFileViewer/tests/TinyFileViewer.Tests/AppDataStoreTests.cs).
   - Added [scenario.md](file:///d:/DEV/vibelab/TinyFileViewer/testcases/TC_R0017_PinnedGroupSortByType/scenario.md).

## Verification
- `dotnet build TinyFileViewer.csproj --no-restore`: Succeeded (0 warnings, 0 errors).
- `dotnet test tests/TinyFileViewer.Tests/TinyFileViewer.Tests.csproj --no-restore`: Passed 136 / 136 tests (0 failed, 0 skipped).
