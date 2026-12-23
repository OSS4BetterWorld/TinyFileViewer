# Request R0013: Share Pinned Group Between Workspaces

## User Request
"allow user to share pinned group from a workspace to other workspace"

## Intent & Scope
- **Intent**: Enable users to share (copy/clone with independent ID, file paths, and per-file highlight colors) a pinned document group from one workspace to one or more other workspaces.
- **Scope**:
  - `Application/Interfaces/CoreInterfaces.cs` (`IAppDataStore`)
  - `Infrastructure/Persistence/JsonAppDataStore.cs`
  - `Presentation/Controls/DocumentCenterControl.xaml`
  - `Presentation/Controls/DocumentCenterControl.xaml.cs`
  - `tests/TinyFileViewer.Tests/AppDataStoreTests.cs`
  - `testcases/TC_R0013_SharePinnedGroup/scenario.md`
