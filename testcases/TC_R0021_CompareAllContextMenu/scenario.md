# Testcase TC_R0021: Tab Context Menu "Compare All" Actions

## Goal
Verify that right-clicking an open document tab shows the new multi-file compare actions:
- `Compare All (N)`
- `Compare All Same Type (K)`
- `Compare All Same Name (M)`

and that each opens a Multi-File Compare tab comparing the matching files at once.

## Preconditions
- TinyFileViewer is running with multiple open document tabs, for example:
  - `C:\dirA\config.json` (Code)
  - `C:\dirB\config.json` (Code)
  - `C:\dirA\notes.md` (Markdown)
  - `C:\dirB\readme.markdown` (Markdown)

## Steps
1. Right-click the `C:\dirA\config.json` tab pill.
   - **Expected**: Context menu shows:
     - `Compare with...`
     - `Compare with <Active Tab>` (when another doc tab is active)
     - Separator
     - `Compare All (4)` (enabled)
     - `Compare All Same Type (2)` (enabled; tooltip mentions `Code`)
     - `Compare All Same Name (2)` (enabled; tooltip mentions `config.json`)
2. Click `Compare All (4)`.
   - **Expected**: A new `Compare All Open (4)` tab opens with `config.json` set as the Baseline, per-file summary chips with `2-Way` buttons, and aligned comparison view.
3. Right-click `C:\dirA\notes.md` and click `Compare All Same Type (2)`.
   - **Expected**: Opens `Compare Same Type: Markdown (2)` showing `notes.md` (baseline) and `readme.markdown`.
4. Right-click `C:\dirA\config.json` and click `Compare All Same Name (2)`.
   - **Expected**: Opens `Compare Same Name: config.json (2)` showing both `config.json` files from `dirA` and `dirB`.
5. In the Multi-File Compare tab, toggle `Ignore Whitespace`, `Ignore Case`, `Only Diffs`, switch the `Baseline` dropdown, and navigate hunks with `◀ Prev` / `Next ▶` or `F7` / `Shift+F7`.
   - **Expected**: Alignment and diff summary update immediately; clicking `2-Way` on a chip opens the standard 2-file `FileCompareControl` for that pair.
6. With only 1 file open (or only 1 file of a given type/name), right-click its tab pill.
   - **Expected**: Corresponding `Compare All*` item is disabled with a clear tooltip.
