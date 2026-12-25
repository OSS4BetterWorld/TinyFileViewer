# Execution Plan — R0030: Dual Section View

## Architecture & Design Patterns
- **State / Model Separation**: Pure WPF-free `DualSectionModels` (`SectionOrientation`, `SectionId`, `SectionCompareMatch`) and `DualSectionAutoCompareService` (filename matching + summary formatting).
- **Observer / Event-driven UI**: Independent tab strips for Section 1 (`Primary`) and Section 2 (`Secondary`) rendered from per-section tab collections, with a focused section indicator.
- **Re-entrant-safe Async Comparison**: Version counter cancels/discards stale background comparison results when users switch tabs rapidly.
- **Theme & UI Rules Compliance**: All new controls have unique `x:Name` identifiers and `sc_*` style classes / tags using `DynamicResource` theme brushes for seamless Dark/Light theme support.

## Behavior Details
1. **Header Controls**:
   - `btn_dual_section` (`Dual View: OFF` / `ON`) toggles dual-section split view.
   - `btn_section_orientation` (visible when Dual View is ON) toggles between **Horizontal** (Left | Right with vertical `GridSplitter`) and **Vertical** (Top / Bottom with horizontal `GridSplitter`).
2. **Per-Section Multi-Tab Management**:
   - Each section maintains its own list of open tabs and active tab.
   - Clicking a section or its tab strip focuses it so `Open File...`, `Compare...`, and Document Center opens go to the focused section.
   - Dragging & dropping files directly onto Section 1 or Section 2 opens them in that section.
   - Tab context menu includes `"Move to Section 2"` / `"Move to Section 1"` and `"Compare with Section 2 active"` / `"Compare with Section 1 active"` when Dual View is ON.
   - Turning Dual View OFF gracefully merges Secondary tabs back into Primary without closing any document.
3. **Auto Compare on Matching Filenames**:
   - When Dual View is ON and both sections' active tabs are non-compare documents with the same filename (case-insensitive):
     - If they point to the exact same full path, displays `"Same file (identical)"`.
     - Otherwise, automatically runs `IFileCompareService` (text diff or binary SHA-256 metadata compare) in the background and shows a compact **Auto-Compare Bar** with diff summary (`+added / -removed / ~modified` or `Identical`), plus **Inline Diff** toggle and **Open Diff Tab** button.
   - Automatically hides when active tabs no longer share the same filename.
