# Execution Plan R0017

1. **Domain & Application Layer**:
   - Add `PinnedSortMode` (`Default`, `TypeAsc`, `TypeDesc`) to `Domain/AppDataModels.cs` and `SortMode` to `PinnedDocumentGroup`.
   - Create `Application/Services/PinnedDocumentSorter.cs` to sort pinned file paths by `FileKind` (from `IFileTypeDetector`), extension, and filename.
2. **Persistence Layer**:
   - Add `SetPinnedGroupSortMode(string groupId, PinnedSortMode sortMode)` (and `workspaceId` overload) to `IAppDataStore` and `JsonAppDataStore`.
3. **Presentation Layer**:
   - Add `cmb_dc_pinned_sort` (`sc_combo`) to `DocumentCenterControl.xaml` Row 2.
   - Sync `cmb_dc_pinned_sort` with the active group's `SortMode`, persist changes, and sort `files` in `RenderPinnedFiles()` and `OnOpenGroupAsTabsClick()`.
4. **Testing & Verification**:
   - Add unit tests in `tests/TinyFileViewer.Tests/PinnedDocumentSorterTests.cs` and `AppDataStoreTests.cs`.
   - Add `testcases/TC_R0017_PinnedGroupSortByType/scenario.md`.
   - Run `dotnet build` and `dotnet test`, write `walkthrough.md`, and commit.
