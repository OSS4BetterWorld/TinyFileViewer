# R0032 Execution Plan

1. In `MainWindow.BuildTabPill`, only render the `Pin` button when `!isPinned`, hiding the `Unpin` button on pinned document tabs.
2. Add test scenario `testcases/TC_R0032_HideTabUnpin/scenario.md`.
3. Build solution with `dotnet build` to verify no regressions.
4. Commit changes to git.
