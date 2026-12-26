# R0034 Tasks

- [x] **T0001**: Plan R0034 checklist feature (`request.md`, `execution_plan.md`, `tasks.md`)
- [x] **T0002**: Add `Domain/ChecklistModels.cs`, update `Domain/AppDataModels.cs`, add `Application/Interfaces/IChecklistStore.cs` and `Application/Services/ChecklistService.cs`
- [x] **T0003**: Implement `IChecklistStore` in `Infrastructure/Persistence/JsonAppDataStore.cs` and `JsonAppDataStore.Checklists.cs`
- [x] **T0004**: Build `WorkspaceChecklistsDialog.xaml(.cs)`, `CopyChecklistDialog.xaml(.cs)`, `GroupChecklistPanelControl.xaml(.cs)`, and integrate into `DocumentCenterControl.xaml(.cs)`
- [x] **T0005**: Add unit tests (`ChecklistTests.cs`) and manual scenario (`testcases/TC_R0034_Checklists/scenario.md`)
- [x] **T0006**: Run `dotnet test` (321/321 passed), write summary & walkthrough, commit all changes
