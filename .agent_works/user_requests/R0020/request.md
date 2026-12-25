# Request R0020 — Selectable Cards & File Explorer Range Selection in Pinned Document Group

## User Request
- Update Pinned Document Group:
  - Replace document checkbox with selectable card.
  - Support File Explorer-style selection:
    1. Click card to select (and Ctrl+Click to toggle).
    2. Draw a selection range (marquee / rubber-band drag rectangle) over cards.
    3. Select range with `Shift` + Click from anchor card.

## Working Scope
- `Application/Services/PinnedSelectionModel.cs`: Pure, testable selection state & range/marquee selection logic (Click, Ctrl+Click, Shift+Click, Ctrl+Shift+Click, Marquee drag, Select All, Clear, Prune).
- `Presentation/Controls/DocumentCenterControl.xaml`: Add marquee overlay `Canvas`/`Rectangle` and host `Grid` inside the pinned files `ScrollViewer` (`grd_pinned_files_host`, `cnv_pinned_marquee`, `rect_pinned_marquee`).
- `Presentation/Controls/DocumentCenterControl.xaml.cs`:
  - Remove per-document `CheckBox` (`chkSelect`) in `BuildPinnedRow`.
  - Style pinned row `Border` as a selectable card (`sc_pinned_card`) with clear selected/unselected visual states (including with custom highlight colors).
  - Handle card Click, Ctrl+Click, Shift+Click, Double-Click (open), and empty-space Click (clear).
  - Handle mouse drag marquee selection over cards with live in-place visual updates (no full rebuild per mouse move).
- `tests/TinyFileViewer.Tests/PinnedSelectionModelTests.cs`: Unit tests covering all selection modes.
- `testcases/TC_R0020_PinnedSelectableCards/scenario.md`: Manual/UI verification scenario.
