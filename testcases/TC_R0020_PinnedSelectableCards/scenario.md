# Test Case TC_R0020 — Pinned Document Group Selectable Cards

## Preconditions
- Open TinyFileViewer and navigate to **Document Center**.
- Ensure the active Pinned Document Group has at least 4 pinned files.

## Scenarios

1. **No Per-Document Checkbox**:
   - Inspect each pinned document card in the Pinned Document Group list.
   - Expected: No individual `CheckBox` appears on the left of each card; the card itself is clickable (`Cursors.Hand`).

2. **Click to Select & Double-Click to Open**:
   - Click card #2.
   - Expected: Card #2 is highlighted as selected; `1 selected` appears in the bulk action bar; clicking card #4 deselects #2 and selects only #4.
   - Double-click card #2.
   - Expected: Card #2 opens in a viewer tab.

3. **Shift+Click Range Selection**:
   - Click card #1, hold `Shift`, and click card #4.
   - Expected: Cards #1 through #4 are selected (`4 selected`).
   - While still holding `Shift`, click card #2.
   - Expected: Selection updates to cards #1 and #2 (`2 selected`).

4. **Ctrl+Click Toggle Selection**:
   - Hold `Ctrl` and click card #4.
   - Expected: Card #4 is added to selection without clearing #1 and #2 (`3 selected`).
   - Hold `Ctrl` and click card #2.
   - Expected: Card #2 is deselected (`2 selected`).

5. **Draw Selection Range (Marquee Drag)**:
   - Press left mouse button on empty space or a card's non-button area and drag across cards #2 and #3.
   - Expected: A translucent accent marquee rectangle is drawn; cards intersecting the rectangle are highlighted in real time and remain selected on mouse release.
   - Click empty space below the cards without dragging.
   - Expected: Selection is cleared (`0 selected`).

6. **Card Action Buttons**:
   - Click `Open`, `Unpin`, or the highlight color dot on any card.
   - Expected: The button action executes normally without starting a marquee drag.
