namespace TinyFileViewer.Presentation.Controls;

public interface IDocumentViewerControl
{
    bool ClickToCopyEnabled { get; set; }
    event EventHandler<string>? StatusChanged;
    void RefreshTheme();
}
