using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace TinyFileViewer.Presentation.Controls;

public enum TabularSaveMode
{
    Cancel,
    Overwrite,
    SaveAsNew
}

/// <summary>
/// Prompts the user whether to overwrite the original file or save as a new file after deleting columns/sheets.
/// </summary>
internal static class TabularDeleteSaveHelper
{
    public static (TabularSaveMode Mode, string? TargetPath) PromptDeleteSaveTarget(
        string originalFilePath,
        string actionDescription,
        string filter)
    {
        string fileName = Path.GetFileName(originalFilePath);
        string message = $"{actionDescription}\n\n" +
                         $"Yes — Overwrite '{fileName}'\n" +
                         $"No — Save as a new file…\n" +
                         $"Cancel — Abort without deleting";

        MessageBoxResult choice = MessageBox.Show(
            message,
            "Delete & Save",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Warning,
            MessageBoxResult.Cancel);

        if (choice == MessageBoxResult.Cancel)
        {
            return (TabularSaveMode.Cancel, null);
        }

        if (choice == MessageBoxResult.Yes)
        {
            return (TabularSaveMode.Overwrite, originalFilePath);
        }

        string ext = Path.GetExtension(originalFilePath);
        string baseName = Path.GetFileNameWithoutExtension(originalFilePath);
        var dialog = new SaveFileDialog
        {
            Title = "Save Modified File As",
            FileName = $"{baseName}_modified{ext}",
            DefaultExt = ext,
            Filter = filter,
            InitialDirectory = Path.GetDirectoryName(originalFilePath)
        };

        return dialog.ShowDialog() == true
            ? (TabularSaveMode.SaveAsNew, dialog.FileName)
            : (TabularSaveMode.Cancel, null);
    }
}
