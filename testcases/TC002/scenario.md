# TC002 — Copy Full or Section of Text File

- **Requirement**: Allow select / copy full content or just a section of content (text file).
- **Steps**:
  1. Open a `.txt` file.
  2. Click `Copy Full` (`btn_text_copy_full`) and verify clipboard contains entire file.
  3. Select a subset of lines using Shift+Click (or enter `txt_range_start` / `txt_range_end` and click `Copy Range` `btn_text_copy_range`, or press `Ctrl+C`).
- **Expected Result**: Clipboard contains only the selected lines/range in exact order.
- **Automated Coverage**: `PagedTextFileSourceTests.GetRangeTextAsync_ExtractsSectionAndColumnsAccurately`.
