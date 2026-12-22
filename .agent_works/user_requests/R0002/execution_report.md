# Execution Report R0002

## Status: Completed

## Verification
- **Build**: `TinyFileViewer.csproj` (`net10.0-windows`) compiled with 0 errors.
- **Unit Tests**: `dotnet test tests/TinyFileViewer.Tests/TinyFileViewer.Tests.csproj` — **19/19 passed** (0 failed, 0 skipped).

## Implemented Features & Fixes
1. **Dark Mode Input & ComboBox Fix**: Custom `ControlTemplate`s for `sc_input` (`TextBox`) and `sc_combo` (`ComboBox`) in [ComponentStyles.xaml](file:///D:/DEV/vibelab/TinyFileViewer/Presentation/Themes/ComponentStyles.xaml) plus `HighlightBgBrush` in [DarkTheme.xaml](file:///D:/DEV/vibelab/TinyFileViewer/Presentation/Themes/DarkTheme.xaml) and [LightTheme.xaml](file:///D:/DEV/vibelab/TinyFileViewer/Presentation/Themes/LightTheme.xaml).
2. **Topbar Updates**: Removed recent dropdown; added `Document Center` button and `Click to Copy: OFF/ON` `ToggleButton` in [MainWindow.xaml](file:///D:/DEV/vibelab/TinyFileViewer/MainWindow.xaml).
3. **Multi-Tab Documents**: [MainWindow.xaml.cs](file:///D:/DEV/vibelab/TinyFileViewer/MainWindow.xaml.cs) manages multiple open document tabs with `Home`, `Pin`, and close (`×`) actions and automatic source disposal.
4. **Document Center**: [DocumentCenterControl.xaml](file:///D:/DEV/vibelab/TinyFileViewer/Presentation/Controls/DocumentCenterControl.xaml) displays persisted Recent Documents and Pinned Document Groups with `Open Group as Tabs`.
5. **Zoom/Pan, Click-to-Copy & Persistent Highlights**:
   - [ImageViewerControl.xaml.cs](file:///D:/DEV/vibelab/TinyFileViewer/Presentation/Controls/ImageViewerControl.xaml.cs): Pan toggle, middle-mouse / `Space+Left-drag` pan, `Ctrl+Wheel` zoom, Click-to-Copy full image.
   - [CsvViewerControl.xaml.cs](file:///D:/DEV/vibelab/TinyFileViewer/Presentation/Controls/CsvViewerControl.xaml.cs): Zoom/pan, Click-to-Copy cell/row, persistent cell/row highlights.
   - [MarkdownViewerControl.xaml.cs](file:///D:/DEV/vibelab/TinyFileViewer/Presentation/Controls/MarkdownViewerControl.xaml.cs) & [TextFileViewerControl.xaml.cs](file:///D:/DEV/vibelab/TinyFileViewer/Presentation/Controls/TextFileViewerControl.xaml.cs): Zoom/pan, Click-to-Copy section/line, persistent section/line highlights saved via [JsonAppDataStore.cs](file:///D:/DEV/vibelab/TinyFileViewer/Infrastructure/Persistence/JsonAppDataStore.cs).
