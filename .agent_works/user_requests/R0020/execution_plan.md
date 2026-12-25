# Execution Plan R0020 — Pinned Document Group Selectable Cards

## Architecture & Design Pattern
- **Model / Controller Separation**: Extract selection state (`SelectedPaths`, `AnchorPath`, `SelectClick`, `ApplyMarqueeSelection`, `SelectAll`, `Clear`, `PruneTo`) into `PinnedSelectionModel` in `Application/Services/` so selection rules are 100% unit-testable without WPF UI dependencies.
- **View (WPF)**: `DocumentCenterControl` owns the visual card borders (`_pinnedCardEntries`), handles mouse down/move/up on `grd_pinned_files_host`, renders the translucent marquee `Rectangle`, and updates card visual states in-place via `ApplyPinnedCardVisualState`.

## Steps
1. **T001**: Implement `Application/Services/PinnedSelectionModel.cs` and unit tests in `tests/TinyFileViewer.Tests/PinnedSelectionModelTests.cs`.
2. **T002**: Update `Presentation/Controls/DocumentCenterControl.xaml` to wrap `sp_pinned_files` in `grd_pinned_files_host` with `cnv_pinned_marquee` and `rect_pinned_marquee`.
3. **T003**: Update `Presentation/Controls/DocumentCenterControl.xaml.cs` to remove per-document `CheckBox`, implement selectable card visuals + Click / Ctrl+Click / Shift+Click / Double-Click + drag marquee selection, and wire `PinnedSelectionModel`.
4. **T004**: Run `dotnet test`, add `testcases/TC_R0020_PinnedSelectableCards/scenario.md`, and write `.agent_works/user_requests/R0020/walkthrough.md`.
