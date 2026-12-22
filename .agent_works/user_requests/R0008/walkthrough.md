# Walkthrough — R0008 (Text File Search F3, Highlighting, F5 Navigation)

1. **Domain & Application (`Domain/TextSearchModels.cs`, `Application/Services/TextSearchService.cs`)**:
   - Added `TextMatchSpan`, `TextSearchMatch`, and `StyledTextSegment`.
   - Implemented `TextSearchService` with `FindMatchesInLine`, `FindAllMatches` (capped at `DefaultMaxMatches = 50_000`), `GetNextMatchIndex` (wrap-around forward/backward), and `SplitTokensWithMatches` (splits syntax tokens at match boundaries so syntax coloring and search highlighting compose cleanly).
2. **Themes & Inline Rendering (`Presentation/Themes/DarkTheme.xaml`, `LightTheme.xaml`, `Presentation/Controls/SyntaxHighlightedLineTextBlock.cs`)**:
   - Added `SearchMatchBgBrush`, `SearchCurrentMatchBgBrush`, and `SearchCurrentMatchFgBrush` to both Dark and Light themes.
   - Added `SearchHighlightContext` and `SearchContext` DependencyProperty to `SyntaxHighlightedLineTextBlock` so visible lines highlight all matches and distinguish the active match.
3. **UI & Keyboard Shortcuts (`Presentation/Controls/TextFileViewerControl.xaml(.cs)`, `MainWindow.xaml.cs`)**:
   - `F3` focuses and selects the search box (`txt_text_search` in View Mode, `txt_edit_find` in Edit Mode).
   - `F5` / `Shift+F5` navigates forward/backward through individual matches (including multiple matches on the same line), scrolling into view, selecting the line, updating the `x/N` badge and status bar.
   - Added `Aa` match-case toggle (`chk_text_match_case`), previous/next buttons (`btn_text_find_prev`, `btn_text_find`), match counter badge (`badge_text_search_count`), and clear button (`btn_text_search_clear` / `Esc`).
4. **Tests (`tests/TinyFileViewer.Tests/TextSearchServiceTests.cs`, `testcases/TC013/scenario.md`)**:
   - Added 7 unit tests and `TC013` manual/UI scenario. All 99 tests pass.
