# Execution Plan — R0008

## Goal
Implement full-featured text search (`F3`) with inline match highlighting (distinguishing all matches vs. the active match) and result navigation (`F5` forward / `Shift+F5` backward) for text files in `TinyFileViewer`.

## Architecture & Design Patterns
- **Clean Architecture**: Pure search matching and token-splitting logic lives in `Domain/TextSearchModels.cs` and `Application/Services/TextSearchService.cs` with zero WPF dependencies.
- **Decorator / Segment-Splitting Pattern**: `TextSearchService.SplitTokensWithMatches` merges `SyntaxToken` spans with `TextMatchSpan` spans so syntax highlighting and search match highlighting compose cleanly without duplicating tokenization logic.
- **Observer / DependencyProperty**: `SyntaxHighlightedLineTextBlock` observes `SearchContext` (`SearchHighlightContext`) and re-renders visible lines when the query or active match changes.
- **Telemetry**: `ViewerTelemetry.Source.StartActivity("TextSearch")` records search query execution and match count.

## Tasks
1. **T0001**: Create `Domain/TextSearchModels.cs` and `Application/Services/TextSearchService.cs`.
2. **T0002**: Add `SearchMatchBgBrush`, `SearchCurrentMatchBgBrush`, `SearchCurrentMatchFgBrush` to `DarkTheme.xaml` and `LightTheme.xaml`, and update `SyntaxHighlightedLineTextBlock.cs` to render highlighted match segments.
3. **T0003**: Update `TextFileViewerControl.xaml(.cs)` and `MainWindow.xaml.cs` to support `F3` (focus/activate search), `F5` / `Shift+F5` (navigate through found results), match counter (`x / N`), match-case toggle, and clear search.
4. **T0004**: Add `TextSearchServiceTests.cs`, `testcases/TC013/scenario.md`, run `dotnet build` & `dotnet test`, write execution summaries/walkthrough/report, and commit.
