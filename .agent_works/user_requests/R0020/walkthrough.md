# Walkthrough R0020 — Pinned Document Group Selectable Cards

## Summary of Changes
1. **Selection Model (`Application/Services/PinnedSelectionModel.cs`)**:
   - Implemented File Explorer-style selection state and operations:
     - `SelectClick`: single click (clears others & sets anchor), `Ctrl+Click` (toggles item & updates anchor), `Shift+Click` (contiguous range from `AnchorPath`), and `Ctrl+Shift+Click` (adds range to existing selection).
     - `ApplyMarqueeSelection`: rubber-band drag selection with replace, `Shift` union, and `Ctrl` toggle modes.
     - `SelectAll`, `DeselectAll`, `Clear`, `Remove`, `PruneTo`, `GetOrderedSelection`.
2. **Marquee Host & Overlay (`Presentation/Controls/DocumentCenterControl.xaml`)**:
   - Wrapped `sp_pinned_files` in `grd_pinned_files_host` inside `sv_pinned_files`, and added `cnv_pinned_marquee` with `rect_pinned_marquee` for the translucent accent selection rectangle.
3. **Selectable Cards & Pointer Handling (`Presentation/Controls/DocumentCenterControl.xaml.cs`)**:
   - Removed the per-document `CheckBox` (`chkSelect`) from `BuildPinnedRow`.
   - Styled each pinned document row as a selectable card (`Tag = "sc_pinned_card"`, `Cursor = Cursors.Hand`) with active/selected border and background styling via `ApplyPinnedCardVisualState` and `HighlightBrushHelper.ApplyRowHighlightBorder`.
   - Added `OnPinnedFilesHostMouseLeftButtonDown`, `OnPinnedFilesHostMouseMove`, `OnPinnedFilesHostMouseLeftButtonUp`, and `OnPinnedFilesHostLostMouseCapture` to handle single-click, `Shift+Click`, `Ctrl+Click`, double-click to open, empty-space click to clear, and live marquee drag selection with in-place visual updates.
4. **Tests & Verification**:
   - Added `tests/TinyFileViewer.Tests/PinnedSelectionModelTests.cs` (6 unit tests).
   - Added manual/UI test scenario `testcases/TC_R0020_PinnedSelectableCards/scenario.md`.
