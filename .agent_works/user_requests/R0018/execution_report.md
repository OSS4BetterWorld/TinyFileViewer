# Execution Report — R0018

## Summary
Implemented a collapsible right-side **SQL Fields** panel in `TextFileViewerControl` (active whenever SQL syntax is selected or a `.sql` file is opened) that parses `SELECT` and `WHERE` clauses and displays extracted key-value pairs for mentioned fields and their values.

## Changes
- `Domain/SqlModels.cs`: Added `SqlClauseKind`, `SqlFieldValuePair`, and `SqlQueryInsights`.
- `Application/Interfaces/CoreInterfaces.cs`: Added `ISqlQueryAnalyzer`.
- `Infrastructure/Parsing/SqlQueryAnalyzer.cs`: Added SQL tokenizer and `SELECT`/`WHERE` clause extractor with OpenTelemetry `ViewerTelemetry.StartSpan("Sql.Analyze")`.
- `Presentation/Controls/TextFileViewerControl.xaml`: Added `btn_sql_panel_toggle` toolbar toggle, `splitter_sql_panel` `GridSplitter`, and `panel_sql_side` collapsible right-side panel with filter input, `SELECT` & `WHERE` sections, copy actions, and click-to-jump-to-line.
- `Presentation/Controls/TextFileViewerControl.xaml.cs`: Wired SQL analysis, expand/collapse state, filtering, clipboard copy, line jumping, and live updates during Edit Mode.
- `tests/TinyFileViewer.Tests/SqlQueryAnalyzerTests.cs`: Added 6 unit tests for `SqlQueryAnalyzer`.
- `testcases/TC_R0018_SqlSidePanel/scenario.md`: Added manual UI test scenario.

## Verification
- `dotnet test tests/TinyFileViewer.Tests/TinyFileViewer.Tests.csproj`: **142 passed, 0 failed, 0 skipped**.
