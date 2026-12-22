# Execution Plan — R0004

1. **T0001 — Infrastructure Verification**:
   - Review `JsonAppDataStore.RenamePinnedGroup` in `Infrastructure/Persistence/JsonAppDataStore.cs` and ensure it handles no-op cases cleanly.
2. **T0002 — Presentation (`DocumentCenterControl`)**:
   - Add `btn_dc_rename_group` in `Presentation/Controls/DocumentCenterControl.xaml`.
   - Implement inline rename mode (`_renamingGroupId`, `BeginRenameGroup`, `CommitRenameGroup`, `CancelRenameGroup`, double-click and context menu on group tabs) in `Presentation/Controls/DocumentCenterControl.xaml.cs`.
3. **T0003 — Unit Tests & Testcase**:
   - Add `PinnedGroups_Rename_PersistsTrimmedNameAndIgnoresWhitespace` to `tests/TinyFileViewer.Tests/AppDataStoreTests.cs`.
   - Create `testcases/TC007/scenario.md`.
   - Run `dotnet test` and `dotnet build` to verify.
4. **T0004 — Documentation & Git Commit**:
   - Write `execution_report.md` and `walkthrough.md` in `.agent_works/user_requests/R0004/`.
   - Commit all changes to git.
