# Test Case: TC_R0019_HtmlSupport

## Objective
Verify full HTML file support (`.html`, `.htm`, `.xhtml`, `.shtml`, `.svg`) including rendered preview, syntax-highlighted source view, edit mode with live split preview, and saving changes.

## Steps & Expected Results
1. **Open HTML/SVG File**: Open `.html`, `.htm`, `.xhtml`, `.shtml`, or `.svg` via File Open dialog or drag-and-drop.
   - Expected: File opens in `HtmlViewerControl` with `Preview` active (WebView2) and toolbar showing `Preview`, `Source (Syntax)`, `Reload`, `Open in Browser`, size badge, and zoom controls.
2. **Switch to Source (Syntax)**: Click `Source (Syntax)`.
   - Expected: Embedded `TextFileViewerControl` displays syntax-highlighted HTML markup with line numbers and `Ctrl+F` search support.
3. **Enter Edit Mode**: Click `Edit Mode: OFF` (or press `Ctrl+E`).
   - Expected: `Edit Mode: ON` activates, `Split Preview` toggle appears (checked by default), editor appears on the left, and live WebView2 preview appears on the right.
4. **Live Edit & Preview**: Modify HTML text in the editor.
   - Expected: Tab shows unsaved indicator (`*`) and live WebView2 preview updates after ~300ms debounce.
5. **Save File**: Press `Ctrl+S` (or Save button) and exit Edit Mode.
   - Expected: Changes persist to disk with encoding/line-ending preserved, dirty state clears, and Preview reloads from disk.
