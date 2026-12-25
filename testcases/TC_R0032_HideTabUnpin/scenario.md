# TC_R0032: Hide Unpin Button on Document Tab

## Preconditions
- TinyFileViewer is running with an active workspace containing at least one Document Center pinned group.

## Steps
1. Open an unpinned document.
   - Expected: The document tab shows the `Pin` button next to the tab title and the `×` close button.
2. Click `Pin` on the document tab.
   - Expected: The document is pinned to the active Document Center group, and the tab updates so the `Unpin` button is hidden (only title and `×` close button remain visible).
3. Open a compare tab.
   - Expected: Neither `Pin` nor `Unpin` button is shown.
4. Unpin the document from the Document Center.
   - Expected: The document is unpinned and its open tab shows the `Pin` button again.
