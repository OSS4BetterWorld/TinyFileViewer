namespace TinyFileViewer.Presentation.Controls;

/// <summary>
/// Contract implemented by document viewer controls that support toggling into Edit Mode.
/// </summary>
public interface IEditableDocumentControl : IDocumentViewerControl
{
    bool IsEditMode { get; }
    bool HasUnsavedChanges { get; }

    event EventHandler<bool>? DirtyStateChanged;
    event EventHandler<bool>? EditModeChanged;
    event EventHandler<string>? FileSaved;

    Task<bool> SetEditModeAsync(bool enabled);
    Task<bool> SaveAsync();
    Task<bool> SaveAsAsync();

    /// <summary>
    /// Prompts user to Save / Discard / Cancel when <see cref="HasUnsavedChanges"/> is true.
    /// Returns true if safe to proceed (saved or discarded), false if cancelled.
    /// </summary>
    Task<bool> ConfirmDiscardOrSaveAsync();
}
