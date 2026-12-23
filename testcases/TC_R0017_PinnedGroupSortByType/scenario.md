# Testcase TC_R0017: Pinned Document Group Sort by Type

## Objective
Verify that pinned documents in a Pinned Document Group can be sorted by file type (`Type (A → Z)` and `Type (Z → A)`), and that the sort selection persists across restarts.

## Preconditions
- TinyFileViewer is running on the Document Center (Home) view.
- A Pinned Document Group contains multiple files of different types (e.g., `.txt`, `.cs`, `.csv`, `.png`, `.md`).

## Steps & Expected Results
1. In the **Pinned Document Groups** card, locate the **Sort:** dropdown (`cmb_dc_pinned_sort`).
   - **Expected**: Dropdown displays `Default`, `Type (A → Z)`, and `Type (Z → A)`.
2. Select `Type (A → Z)`.
   - **Expected**: Pinned rows immediately reorder alphabetically by their file type badge (`CODE`, `CSV`, `IMAGE`, `MARKDOWN`, `TEXT`, etc.), and within the same type by extension and file name.
3. Select `Type (Z → A)`.
   - **Expected**: Pinned rows reorder in descending file type order.
4. Click **Open Group as Tabs**.
   - **Expected**: Tabs open in the current sorted order.
5. Restart TinyFileViewer and reopen Document Center.
   - **Expected**: The group's selected sort mode is preserved.
