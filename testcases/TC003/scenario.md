# TC003 — View Markdown & Copy Full / Section

- **Requirement**: Support viewing Markdown files and selecting/copying full or partial content.
- **Steps**:
  1. Open a `.md` file.
  2. Verify `Rendered` mode (`fdsv_markdown`) displays headings, lists, code blocks, blockquotes, and tables.
  3. Drag to select a paragraph and click `Copy Selected` (`btn_md_copy_sel`) or `Ctrl+C`.
  4. Switch to `Raw (Virtualized)` (`btn_md_mode_raw`) and click `Copy Full Markdown` (`btn_md_copy_full`).
- **Expected Result**: Both rendered preview selection and raw virtualized copy work accurately.
- **Automated Coverage**: `MarkdownParserTests.Parse_SupportsHeadingsCodeListsQuotesTablesAndInlines`.
