# TC_R0038: Pinned Document Context Menu — Open Folder

## Preconditions
- TinyFileViewer is running on the Document Center screen.
- At least one pinned document group contains an existing file on disk.

## Steps
1. Right-click a pinned document card whose file exists on disk.
   - Expected: The context menu displays `Open Folder` right below `Open`.
2. Click `Open Folder`.
   - Expected: Windows File Explorer opens the containing folder with that document selected, and the status bar displays `Opened folder: <folder path>`.
3. Move or delete a pinned document while keeping its parent folder, then right-click the card and click `Open Folder`.
   - Expected: File Explorer opens the existing containing folder, and the status bar displays `Opened folder: <folder path>`.
4. Delete both a pinned document and its parent folder, then right-click the card and click `Open Folder`.
   - Expected: No crash occurs, and the status bar displays `Containing folder not found: <folder path>`.
