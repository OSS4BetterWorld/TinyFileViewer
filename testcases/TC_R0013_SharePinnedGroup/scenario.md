# Test Case: TC_R0013_SharePinnedGroup

## Requirement
Allow user to share a pinned document group from a workspace to another workspace.

## Preconditions
- At least two workspaces exist (e.g., `Default Workspace` and `Project Beta`).
- `Default Workspace` has a pinned group (e.g., `Specs`) containing at least one pinned file, optionally with highlight colors.

## Steps
1. Open the Document Center in `Default Workspace` and select the `Specs` pinned group.
2. Click the **Share** button (`btn_dc_share_group`) in the Pinned Document Groups header (or right-click the group tab and choose **Share to Workspace -> Project Beta**).
3. In the Share popup, select `Project Beta` and click **Share**.
4. Switch to `Project Beta` using the Workspace Picker.

## Expected Results
- Status bar confirms the group was shared to `Project Beta`.
- `Project Beta` now contains a `Specs` pinned group with the same pinned file paths and highlight colors.
- Modifying or unpinning files in `Project Beta`'s `Specs` group does not affect `Default Workspace`'s `Specs` group.
- When only one workspace exists, the **Share** button is disabled with a helpful tooltip.
