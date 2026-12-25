# R0022 Execution Plan

1. Reproduce the exception when constructing `ImageViewerControl` and opening an image file via `MainWindow.OpenFileAsync`.
2. Identify the root cause in the WPF initialization sequence.
3. Apply minimal, consistent fix in `ImageEditorPanelControl.xaml.cs`.
4. Add an STA regression test in `tests/TinyFileViewer.Tests/ImageViewerControlTests.cs`.
5. Run `dotnet test` and the runtime probe to confirm fix.
6. Save walkthrough and testcase documentation.
