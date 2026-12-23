# Testcase TC_R0016: Context Menu "Compare with..."

## Objective
Verify that clicking `"Compare with..."` (or `"Compare with <file>"` / `"Compare Files"`) opens a Compare tab without crashing the application.

## Preconditions
- TinyFileViewer is running.
- At least one document file is open in a tab.

## Steps & Expected Results
1. Right-click an open document tab pill in the tab strip.
   - **Expected**: Context menu opens showing `"Compare with..."`.
2. Click `"Compare with..."`.
   - **Expected**:
     - Application does **not** crash.
     - A new Compare tab (`Compare: <filename> ↔ ...`) opens and becomes active.
     - Left file selector is pre-selected to the right-clicked file; Right file selector is empty/unselected.
3. (Optional) Right-click another open document tab pill and click `"Compare with <active-file>"`.
   - **Expected**: Compare tab opens with both Left and Right files populated and diff rendered.
