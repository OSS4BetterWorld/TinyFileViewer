# R0028 Tasks

- [x] Analyze request & inspect existing `TextFileViewerControl`, `AppDataModels`, `JsonAppDataStore`, `MainWindow`, themes.
- [ ] Add `Domain/TextAttentionModels.cs` and `TextAttentionConfigs` on `AppDataState`.
- [ ] Add `GetTextAttentionConfig` / `SaveTextAttentionConfig` to `IAppDataStore` and `JsonAppDataStore`.
- [ ] Implement `Application/Services/TextAttentionService.cs`.
- [ ] Add AttentionLines brushes to `DarkTheme.xaml` and `LightTheme.xaml`.
- [ ] Create `Presentation/Controls/AttentionLinesDialog.xaml` (`.cs`) for editing line numbers & source file.
- [ ] Update `TextFileViewerControl.xaml` & `.xaml.cs` with AttentionLines UI, auto highlight/compare, `Shift+V`, `Shift+I`.
- [ ] Update `MainWindow.xaml.cs` to wire persistence and cross-tab sync for same-name files.
- [ ] Add unit tests & `testcases/TC_R0028_TextAttentionLines/scenario.md`.
- [ ] Run `dotnet test` and verify everything passes.
