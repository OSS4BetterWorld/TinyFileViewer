# Test Case TC0003 — Code File Syntax Highlight View

## Preconditions
- TinyFileViewer application is built and running.
- Sample code files exist (e.g., `.cs`, `.json`, `.xaml`, `.py`, `.sql`).

## Steps
1. Open a `.cs` file via `Open File` or Document Center.
   - **Expected**: Topbar badge displays `CODE`.
   - **Expected**: Toolbar `Syntax:` selector (`cmb_syntax_lang`) shows `C#`.
   - **Expected**: Keywords, types, strings, numbers, function calls, and single/multi-line comments render with distinct syntax colors.
2. Switch theme between `Dark` and `Light`.
   - **Expected**: Syntax token colors update immediately to match the active theme palette.
3. Change `Syntax:` selector (`cmb_syntax_lang`) to `Plain Text` and back to `C#`.
   - **Expected**: View toggles between plain text and syntax-highlighted rendering without losing scroll position or line highlights.
4. Open a `.txt` file and select `JSON` in `Syntax:`.
   - **Expected**: Plain text file defaults to `Plain Text` (`TEXT` badge) and can be manually highlighted as JSON.
