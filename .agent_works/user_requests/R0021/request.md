# R0021 — Tab Context Menu "Compare All" Actions

## User Request
Update Tab Context Menu:
- add `Compare All` => compare all opened files at once
- add `Compare All same type` => compare all opened files (same file type) at once
- add `Compare All same name` => compare all opened files (same name) at once

## Scope
- `Domain/MultiFileCompareModels.cs`
- `Application/Services/CompareTargetSelector.cs`
- `Application/Services/MultiFileCompareService.cs`
- `Presentation/Controls/MultiFileCompareControl.xaml` & `.xaml.cs`
- `MainWindow.xaml.cs`
- `tests/TinyFileViewer.Tests/MultiFileCompareTests.cs`
- `testcases/TC_R0021_CompareAllContextMenu/scenario.md`
