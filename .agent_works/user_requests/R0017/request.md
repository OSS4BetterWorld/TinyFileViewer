# Request R0017

- **User Request**:
  ```
  update Pinned Document Group:
  - sort document by: type
  ```
- **Intent**: Feature enhancement
- **Scope**:
  - `Domain/AppDataModels.cs`: Add `PinnedSortMode` enum (`Default`, `TypeAsc`, `TypeDesc`) and `SortMode` property on `PinnedDocumentGroup`.
  - `Application/Services/PinnedDocumentSorter.cs`: Pure sorting helper using `IFileTypeDetector` (`FileKind`, then extension, then file name, then full path).
  - `Application/Interfaces/CoreInterfaces.cs` & `Infrastructure/Persistence/JsonAppDataStore.cs`: Add `SetPinnedGroupSortMode(...)` and persist `SortMode` per pinned group.
  - `Presentation/Controls/DocumentCenterControl.xaml(.cs)`: Add `Sort` selector (`cmb_dc_pinned_sort`) in Pinned Document Groups, apply sorting in `RenderPinnedFiles()` and `OnOpenGroupAsTabsClick`.
  - `tests/TinyFileViewer.Tests/`: Add unit tests for `PinnedDocumentSorter` and `JsonAppDataStore.SetPinnedGroupSortMode`.
  - `testcases/TC_R0017_PinnedGroupSortByType/scenario.md`: Add UI test scenario.
