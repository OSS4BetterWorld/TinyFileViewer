# Walkthrough — R0003: Code File Syntax Highlight View

## Changes Made
1. **Domain**:
   - Added `FileKind.Code` in `Domain/FileKind.cs`.
   - Added `SyntaxTokenKind`, `SyntaxLexerMode`, `SyntaxToken`, `SyntaxLineState`, and `SyntaxLanguage` in `Domain/SyntaxModels.cs`.
2. **Application**:
   - Added `ISyntaxHighlighter` in `Application/Interfaces/CoreInterfaces.cs`.
   - Updated `FileTypeDetector` in `Application/Services/FileTypeDetector.cs` to classify code, markup, and config extensions as `FileKind.Code`.
3. **Infrastructure**:
   - Added `CodeSyntaxHighlighter` in `Infrastructure/Parsing/CodeSyntaxHighlighter.cs` supporting 17 languages (`C#`, `Python`, `JavaScript`, `TypeScript`, `JSON`, `XML/XAML`, `HTML`, `CSS/SCSS`, `SQL`, `PowerShell`, `Shell/Bash`, `YAML`, `INI/TOML`, `Go`, `Rust`, `C/C++`, `Java/Kotlin`) plus `Plain Text`, with multi-line block comment state.
4. **Presentation**:
   - Added `Syntax*Brush` palette entries to `Presentation/Themes/DarkTheme.xaml` and `Presentation/Themes/LightTheme.xaml`.
   - Added `SyntaxHighlightedLineTextBlock` in `Presentation/Controls/SyntaxHighlightedLineTextBlock.cs`.
   - Updated `TextFileViewerControl` (`cmb_syntax_lang` selector, block-comment precomputation up to 50,000 lines, theme refresh) and `MainWindow.xaml.cs` (`FileKind.Code` routing and expanded `OpenFileDialog` filter).
5. **Tests**:
   - Added `tests/TinyFileViewer.Tests/CodeSyntaxHighlighterTests.cs` and `testcases/TC0003/scenario.md`.
