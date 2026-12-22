# User Request — R0008

## Request Summary
Add Search (`F3`) feature for text files:
- Highlight matched text in the text viewer.
- Use `F5` to navigate through found results (and `Shift+F5` for previous result).

## Classification
- **Intent**: Feature Implementation (Domain, Application, Presentation, Themes, Tests)
- **Project Structure**: Familiar (.NET 10 WPF Clean Architecture)
- **Scope**: `Domain/TextSearchModels.cs`, `Application/Services/TextSearchService.cs`, `Presentation/Themes/`, `Presentation/Controls/SyntaxHighlightedLineTextBlock.cs`, `Presentation/Controls/TextFileViewerControl.xaml(.cs)`, `MainWindow.xaml.cs`, `tests/TinyFileViewer.Tests/`, `testcases/TC013/`
