# Request R0003

## User Request
- Support code file syntax highlight view

## Intent & Working Scope
- **Domain/**:
  - Add `FileKind.Code` to `FileKind` enum.
  - Add `SyntaxModels.cs` (`SyntaxTokenKind`, `SyntaxToken`, `SyntaxLineState`, `SyntaxLanguage`).
- **Application/**:
  - Update `FileTypeDetector` to classify code/config/markup files (`.cs`, `.py`, `.js`, `.jsx`, `.ts`, `.tsx`, `.json`, `.xml`, `.xaml`, `.csproj`, `.html`, `.htm`, `.css`, `.scss`, `.sql`, `.ps1`, `.sh`, `.yaml`, `.yml`, `.ini`, `.cfg`, `.go`, `.rs`, `.c`, `.cpp`, `.h`, `.hpp`, `.java`, `.kt`, `.rb`, `.php`, `.lua`, `.toml`) as `FileKind.Code`.
  - Add `ISyntaxHighlighter` to `CoreInterfaces.cs`.
- **Infrastructure/**:
  - Implement `CodeSyntaxHighlighter` in `Infrastructure/Parsing/CodeSyntaxHighlighter.cs` with table-driven language definitions and fast single-pass per-line scanner supporting multi-line block comments.
- **Presentation/**:
  - Add syntax token brushes (`SyntaxKeywordBrush`, `SyntaxTypeBrush`, `SyntaxStringBrush`, `SyntaxCommentBrush`, `SyntaxNumberBrush`, `SyntaxOperatorBrush`, `SyntaxPreprocessorBrush`, `SyntaxTagBrush`, `SyntaxAttributeBrush`, `SyntaxFunctionBrush`, `SyntaxKeyBrush`) to `DarkTheme.xaml` and `LightTheme.xaml`.
  - Update `TextFileViewerControl` (and add `SyntaxHighlightedLineTextBlock` helper) so code files render with syntax highlighting, multi-line block-comment state, and a toolbar language selector (`Plain Text` / auto-detected language / manual override), while preserving virtualization, zoom/pan, line highlighting, click-to-copy, search, and copy range.
  - Update `MainWindow.xaml.cs` to pass `ISyntaxHighlighter` and auto-detect language for `FileKind.Code` (and expand `OpenFileDialog` filter).
- **Tests/**:
  - Add `tests/TinyFileViewer.Tests/CodeSyntaxHighlighterTests.cs` covering language detection, C#, Python, JSON, XML/HTML, SQL, CSS, block comments, and `FileTypeDetector` updates.
