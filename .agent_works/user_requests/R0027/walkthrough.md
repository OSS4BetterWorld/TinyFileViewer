# Walkthrough R0027 — Move Pinned Docs Between Groups, Double-Click Open, & Context Menu Open Selected

## Summary of Changes
1. **Persistence & Core Interface (`CoreInterfaces.cs`, `JsonAppDataStore.cs`)**:
   - Added `MovePinnedFilesToGroup` overloads to `IAppDataStore` and `JsonAppDataStore`.
   - Moves one or more pinned file paths from source group to target group in the active (or specified) workspace, preserving per-file highlight colors and avoiding duplicate entries.
2. **Bulk Action Bar (`DocumentCenterControl.xaml`, `DocumentCenterControl.xaml.cs`)**:
   - Added `btn_dc_move_selected` ("Move to") to `bar_dc_pinned_multiselect`, enabled when at least one card is selected and more than one group exists in the workspace.
3. **Card Context Menu & Double-Click (`DocumentCenterControl.xaml.cs`)**:
   - Attached `ContextMenuOpening` to each pinned card so the menu is rebuilt dynamically with live selection counts and group list.
   - Added **Open**, **Open Selected (N)** (when multiple cards are selected), and **Move to Group** / **Move Selected (N) to Group** submenu.
   - Hardened `FindCardPathFromSource` and `IsDescendantOfButton` to traverse `LogicalTreeHelper.GetParent` for `ContentElement` nodes and handled `e.ClickCount >= 2` for reliable double-click-to-open.
4. **Tests (`AppDataStoreTests.cs`)**:
   - Added `MovePinnedFilesToGroup_MovesFilesAndPreservesHighlightColors` and `MovePinnedFilesToGroup_SameGroupOrMissingTarget_ReturnsZero`.
