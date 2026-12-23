# R0018 Tasks

- [x] **T0001**: Add `Microsoft.Data.Sqlite.Core` (`8.0.8`) + `SQLitePCLRaw.bundle_green` (`2.1.10`) dependencies, `FileKind.Sqlite`, `Domain/SqliteModels.cs`, and `ISqliteDatabaseReader`.
- [x] **T0002**: Implement `Infrastructure/Files/SqliteDatabaseReader.cs` and update `Application/Services/FileTypeDetector.cs`.
- [x] **T0003**: Build `Presentation/Controls/SqliteViewerControl.xaml` & `.xaml.cs` and integrate into `MainWindow.xaml.cs`.
- [x] **T0004**: Write unit tests (`tests/TinyFileViewer.Tests/SqliteDatabaseReaderTests.cs`), testcase (`testcases/TC0018/scenario.md`), verify `dotnet test` (151 passed), and commit.
