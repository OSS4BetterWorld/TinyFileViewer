# Request R0030: Dual Section View with Auto Compare

## User Request
Add Dual Section View (allow toggle for horizontal or vertical):
- Each Section View can have multiple open tabs
- Auto compare active tab documents between 2 sections when documents have same names

## Intent & Scope
- **Intent**: Feature enhancement (WPF desktop UI + Clean Architecture domain/application services)
- **Working Scope**:
  - `Domain/DualSectionModels.cs`
  - `Application/Services/DualSectionAutoCompareService.cs`
  - `MainWindow.xaml`
  - `MainWindow.xaml.cs`
  - `tests/TinyFileViewer.Tests/DualSectionTests.cs`
  - `testcases/TC0030_DualSectionView/scenario.md`
