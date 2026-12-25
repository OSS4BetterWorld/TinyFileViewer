# R0032 Walkthrough

1. Inspected `MainWindow.BuildTabPill` and found the `Pin`/`Unpin` button rendered for all non-compare document tabs.
2. Wrapped the button creation in `if (!isPinned)` so the `Unpin` button is hidden on pinned tabs while `Pin` continues to appear on unpinned tabs.
3. Verified the project compiles cleanly with `dotnet build --no-restore`.
4. Added test scenario `testcases/TC_R0032_HideTabUnpin/scenario.md`.
