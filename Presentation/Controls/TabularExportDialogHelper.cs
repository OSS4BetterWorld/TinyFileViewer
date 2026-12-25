using System.IO;
using System.Text;
using System.Windows;
using Microsoft.Win32;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Infrastructure.Files;

namespace TinyFileViewer.Presentation.Controls;

/// <summary>
/// Shared SaveFileDialog and file-writing helper for CSV and XLSX tabular selection exports.
/// </summary>
internal static class TabularExportDialogHelper
{
    public static bool PromptSaveAndWrite(
        string sourceFilePath,
        string? sheetName,
        TabularExportFormat defaultFormat,
        char csvDelimiter,
        IReadOnlyList<IReadOnlyList<string>> rows,
        TabularExportScope scope,
        out string? savedPath,
        out string? errorMessage)
    {
        savedPath = null;
        errorMessage = null;

        string baseName = Path.GetFileNameWithoutExtension(sourceFilePath);
        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = "export";
        }

        string suffix = TabularExportService.GetDefaultSuffix(scope);
        string defaultExt = defaultFormat switch
        {
            TabularExportFormat.Xlsx => ".xlsx",
            TabularExportFormat.Tsv => ".tsv",
            _ => ".csv"
        };

        string filter = defaultFormat switch
        {
            TabularExportFormat.Xlsx =>
                "Excel Workbook (*.xlsx)|*.xlsx|CSV (Delimited) (*.csv)|*.csv|TSV (Tab-delimited) (*.tsv)|*.tsv|Text (*.txt)|*.txt",
            TabularExportFormat.Tsv =>
                "TSV (Tab-delimited) (*.tsv)|*.tsv|CSV (Delimited) (*.csv)|*.csv|Excel Workbook (*.xlsx)|*.xlsx|Text (*.txt)|*.txt",
            _ =>
                "CSV (Delimited) (*.csv)|*.csv|TSV (Tab-delimited) (*.tsv)|*.tsv|Excel Workbook (*.xlsx)|*.xlsx|Text (*.txt)|*.txt"
        };

        var dialog = new SaveFileDialog
        {
            Title = $"Save {TabularExportService.GetScopeLabel(scope)} to File",
            FileName = $"{baseName}_{suffix}{defaultExt}",
            DefaultExt = defaultExt,
            Filter = filter,
            InitialDirectory = Path.GetDirectoryName(sourceFilePath)
        };

        if (dialog.ShowDialog() != true)
        {
            return false;
        }

        try
        {
            TabularExportFormat targetFormat = TabularExportService.ResolveFormatFromPath(dialog.FileName, defaultFormat);
            switch (targetFormat)
            {
                case TabularExportFormat.Xlsx:
                    XlsxWorkbookWriter.WriteSingleSheet(dialog.FileName, sheetName ?? baseName, rows);
                    break;
                case TabularExportFormat.Tsv:
                    File.WriteAllText(
                        dialog.FileName,
                        TabularExportService.FormatDelimited(rows, '\t'),
                        new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                    break;
                default:
                    File.WriteAllText(
                        dialog.FileName,
                        TabularExportService.FormatDelimited(rows, csvDelimiter),
                        new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                    break;
            }

            savedPath = dialog.FileName;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            errorMessage = ex.Message;
            MessageBox.Show(
                $"Failed to save file:\n{ex.Message}",
                "Save Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return false;
        }
    }
}
