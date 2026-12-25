# Test Case TC0030: Dual Section View & Auto Compare

## Objective
Verify Dual Section View supports:
1. Toggling Dual Section View ON/OFF
2. Switching layout orientation between Horizontal (Left | Right) and Vertical (Top / Bottom)
3. Multiple open tabs independently in both Section 1 and Section 2
4. Moving tabs between sections and drag-dropping files onto a target section
5. Automatically comparing active tabs when both sections display documents with the same filename

## Steps
1. Open two files from different folders with the same name (e.g., `dirA/config.json` and `dirB/config.json`) plus a third file (`notes.txt`).
2. Click **Dual View: OFF** in the top toolbar.
   - Expected: Dual Section View turns ON, two sections appear side-by-side (Horizontal) with a draggable splitter and independent tab strips.
3. Click **◫ Horizontal**.
   - Expected: Layout switches to Vertical (Top / Bottom) with a horizontal splitter; clicking again restores Horizontal.
4. Open additional tabs in Section 1 and Section 2 (or right-click a tab → **Move to Section 2** / **Move to Section 1**).
   - Expected: Each section independently tracks and switches between multiple open tabs.
5. Activate `dirA/config.json` in Section 1 and `dirB/config.json` in Section 2.
   - Expected: The **AUTO COMPARE** banner appears automatically showing diff summary (`+added / -removed / ~modified` or `Identical`).
6. Click **Show Inline Diff**.
   - Expected: Side-by-side diff view renders inline inside the dual workspace.
7. Switch Section 2 to `notes.txt`.
   - Expected: The **AUTO COMPARE** banner automatically hides.
8. Click **Dual View: ON** to turn it OFF.
   - Expected: All tabs from Section 2 merge back into the single tab strip with no documents closed.
