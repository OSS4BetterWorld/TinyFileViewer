# Walkthrough — R0030: Dual Section View

## Summary
Added **Dual Section View** with independent multi-tab strips per section, Horizontal/Vertical split orientation toggle, and automatic comparison when both sections' active tabs share the same filename.

## Changes Made
1. **Domain Models** — `Domain/DualSectionModels.cs`
   - `SectionOrientation` (`Horizontal`, `Vertical`)
   - `SectionId` (`Primary`, `Secondary`)
   - `SectionCompareMatch` (normalized full paths, filename, `IsSameFullPath` flag)
2. **Application Services** — WPF-free and unit-tested
   - `Application/Services/DualSectionAutoCompareService.cs` — case-insensitive filename matching, active-tab match evaluation, text & binary diff summary formatting.
   - `Application/Services/DualSectionTabStore.cs` — generic per-section tab manager handling add, remove, cross-section move, orientation toggle, focus tracking, automatic neighbor split on enable, and lossless tab merge on disable.
3. **UI & Integration** — `MainWindow.xaml` & `MainWindow.xaml.cs`
   - Header controls: `btn_dual_section` (`Dual View: OFF` / `ON`) and `btn_section_orientation` (`◫ Horizontal` ↔ `⬒ Vertical`).
   - Dual split workspace (`grid_dual_split`) with resizable `GridSplitter`, independent tab strips (`sp_section1_tabs`, `sp_section2_tabs`), focus border highlighting, empty-state placeholders, and per-section drag-and-drop.
   - Context menu actions in Dual View: **Move to Section 1 / 2** and **Compare with Section 1 / 2 (...)**.
   - **Auto-Compare Banner** (`border_auto_compare_bar`): automatically runs `IFileCompareService` (with stale-result version guard) when active tabs in both sections have matching filenames; provides **Show Inline Diff** toggle (`grid_auto_compare_inline_host`) and **Open Diff Tab** button.
   - All new controls have `x:Name` and `Tag="sc_..."` identifiers using `DynamicResource` theme brushes.
4. **Tests & Documentation**
   - `tests/TinyFileViewer.Tests/DualSectionTests.cs` (11 unit tests, all passing)
   - `testcases/TC0030_DualSectionView/scenario.md`

## Verification
- `dotnet build TinyFileViewer.csproj --no-restore`: **0 Errors**
- `dotnet test tests/TinyFileViewer.Tests/TinyFileViewer.Tests.csproj --no-restore`: **277 passed, 1 failed** (all 11 new `DualSectionTests` passed; the single failure is the pre-existing unrelated `ImageAndThemeTests.ThemeManager_SupportsDarkLightAndCustomThemes` pack-URI resolution failure).
