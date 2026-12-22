# Walkthrough R0002

## Summary of Changes
1. **Dark Mode Input & ComboBox Fix** (`Presentation/Themes/ComponentStyles.xaml`):
   - Replaced default Aero2 templates on `sc_input` (`TextBox`) and `sc_combo` (`ComboBox`) with custom `ControlTemplate`s bound to `BgElevatedBrush`, `BgPrimaryBrush`, `BgHoverBrush`, `BorderSubtleBrush`, and `TextPrimaryBrush`.
   - Added `HighlightBgBrush` and `HighlightBorderBrush` to `DarkTheme.xaml` and `LightTheme.xaml`, plus `sc_toggle_btn` and `sc_card` styles.

2. **Topbar, Multi-Tab & Document Center** (`MainWindow.xaml`, `MainWindow.xaml.cs`, `DocumentCenterControl.xaml`, `DocumentCenterControl.xaml.cs`):
   - Removed the `Recent:` dropdown from the topbar.
   - Added `Click to Copy: OFF/ON` `ToggleButton` to the topbar, propagating `ClickToCopyEnabled` to all open document tabs.
   - Implemented multi-tab document management (`_tabs`, tab strip with Home tab, Pin button, and Close `×` button that disposes file sources).
   - Built `DocumentCenterControl` as the home page when no file is open, displaying the persistent **Recent Documents** list and **Pinned Document Groups** (with group tabs, `+ New Group`, `Pin`, `Unpin`, `Delete Group`, and `Open Group as Tabs`).

3. **Zoom / Pan, Click-to-Copy & Persistent Highlighting**:
   - **ImageViewerControl**: Added `Pan` toggle button, middle-mouse and `Space+Left-drag` panning, and Click-to-Copy full image.
   - **CsvViewerControl**: Added `Ctrl+Wheel` & toolbar zoom, middle-mouse pan, Click-to-Copy cell/row, and persistent cell/row highlighting (`Ctrl+H`, toolbar buttons, context menu) saved to `%LocalAppData%\TinyFileViewer\appdata.json`.
   - **MarkdownViewerControl & TextFileViewerControl**: Added `Ctrl+Wheel` & toolbar zoom, middle-mouse pan, Click-to-Copy Markdown section (or line in Raw/Text mode), and persistent section/line highlighting saved to AppData.

4. **AppData Persistence & Tests** (`Domain/AppDataModels.cs`, `Application/Interfaces/CoreInterfaces.cs`, `Infrastructure/Persistence/JsonAppDataStore.cs`, `tests/TinyFileViewer.Tests/AppDataStoreTests.cs`):
   - Implemented atomic JSON persistence in `%LocalAppData%\TinyFileViewer\appdata.json`.
   - Added unit tests for recent documents, pinned groups, CSV highlights, and Markdown highlights.
