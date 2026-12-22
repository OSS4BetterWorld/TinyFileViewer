# Execution Plan — R0003

## Architecture & Design Patterns
- **Strategy / Table-Driven Language Registry**: `SyntaxLanguage` defines language rules (line comments, block comment delimiters, string styles, keywords, type keywords, ruleset kind). `CodeSyntaxHighlighter` scans any line using the selected `SyntaxLanguage` without external dependencies.
- **Clean Architecture**: `SyntaxToken`, `SyntaxLanguage`, `SyntaxTokenKind` live in `Domain/`; `ISyntaxHighlighter` in `Application/Interfaces/`; `CodeSyntaxHighlighter` in `Infrastructure/Parsing/`; WPF rendering (`SyntaxHighlightedLineTextBlock` + `TextFileViewerControl` integration + theme brushes) in `Presentation/`.
- **Virtualization & Performance**: `TextFileViewerControl` keeps `VirtualizingTextLineList` for 100MB+ files. Block-comment start states (`bool[]`) are precomputed for files up to 50,000 lines in O(N) so jumping to any line renders accurate block comments.

## Tasks
1. **T0001**: Add `FileKind.Code`, `SyntaxModels.cs`, `ISyntaxHighlighter`, and update `FileTypeDetector`.
2. **T0002**: Implement `CodeSyntaxHighlighter` in `Infrastructure/Parsing/CodeSyntaxHighlighter.cs`.
3. **T0003**: Add syntax brushes to `DarkTheme.xaml` and `LightTheme.xaml`, implement `SyntaxHighlightedLineTextBlock`, and integrate into `TextFileViewerControl` and `MainWindow`.
4. **T0004**: Add unit tests in `tests/TinyFileViewer.Tests/CodeSyntaxHighlighterTests.cs` and run `dotnet test` + `dotnet build`.
5. **T0005**: Write execution report, walkthrough, and commit all changes.
