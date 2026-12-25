using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TinyFileViewer.Application.Services;

namespace TinyFileViewer.Presentation.Controls;

public partial class FileRenameDialog : Window
{
    private sealed record BatchPreviewRow(
        string OldPath,
        string OldFileName,
        string NewFileName,
        string StatusText);

    private readonly bool _isBatchMode;
    private readonly string? _singleFilePath;
    private readonly IReadOnlyList<string> _batchFilePaths;
    private IReadOnlyList<BatchRenamePreviewItem> _currentBatchPreview = [];

    public string? SingleNewFileName { get; private set; }
    public IReadOnlyList<BatchRenamePreviewItem> BatchItemsToRename { get; private set; } = [];

    /// <summary>Single-file rename constructor.</summary>
    public FileRenameDialog(string filePath)
    {
        InitializeComponent();
        _isBatchMode = false;
        _singleFilePath = Path.GetFullPath(filePath);
        _batchFilePaths = [];

        string fileName = Path.GetFileName(_singleFilePath);
        Title = $"Rename File — {fileName}";
        sp_single_mode.Visibility = Visibility.Visible;
        grd_batch_mode.Visibility = Visibility.Collapsed;
        dg_batch_preview.Visibility = Visibility.Collapsed;

        txt_single_new_name.Text = fileName;
        lbl_single_path.Text = Path.GetDirectoryName(_singleFilePath) ?? string.Empty;

        Loaded += (_, _) =>
        {
            txt_single_new_name.Focus();
            int extIndex = fileName.LastIndexOf('.');
            if (extIndex > 0)
            {
                txt_single_new_name.Select(0, extIndex);
            }
            else
            {
                txt_single_new_name.SelectAll();
            }
        };

        UpdateSingleValidation();
    }

    /// <summary>Batch rename constructor.</summary>
    public FileRenameDialog(IReadOnlyList<string> filePaths)
    {
        InitializeComponent();
        _isBatchMode = true;
        _singleFilePath = null;
        _batchFilePaths = filePaths.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        Title = $"Batch Rename ({_batchFilePaths.Count} files)";
        Width = 680;
        SizeToContent = SizeToContent.Manual;
        Height = 460;

        sp_single_mode.Visibility = Visibility.Collapsed;
        grd_batch_mode.Visibility = Visibility.Visible;
        dg_batch_preview.Visibility = Visibility.Visible;

        Loaded += (_, _) => txt_batch_prefix.Focus();
        UpdateBatchPreview();
    }

    private void OnSingleNameTextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isBatchMode)
        {
            UpdateSingleValidation();
        }
    }

    private void UpdateSingleValidation()
    {
        if (_singleFilePath is null) return;
        string candidate = txt_single_new_name.Text.Trim();
        string originalName = Path.GetFileName(_singleFilePath);

        if (string.Equals(candidate, originalName, StringComparison.Ordinal))
        {
            lbl_single_error.Visibility = Visibility.Collapsed;
            btn_rename_confirm.IsEnabled = false;
            return;
        }

        string? error = FileRenameService.ValidateNewFileName(_singleFilePath, candidate);
        if (error is not null)
        {
            lbl_single_error.Text = error;
            lbl_single_error.Visibility = Visibility.Visible;
            btn_rename_confirm.IsEnabled = false;
        }
        else
        {
            lbl_single_error.Visibility = Visibility.Collapsed;
            btn_rename_confirm.IsEnabled = true;
        }
    }

    private void OnBatchOptionChanged(object sender, TextChangedEventArgs e)
    {
        if (_isBatchMode)
        {
            UpdateBatchPreview();
        }
    }

    private void OnBatchMatchCaseClick(object sender, RoutedEventArgs e)
    {
        if (_isBatchMode)
        {
            UpdateBatchPreview();
        }
    }

    private void UpdateBatchPreview()
    {
        var options = new BatchRenameOptions(
            Prefix: txt_batch_prefix.Text,
            Suffix: txt_batch_suffix.Text,
            FindText: txt_batch_find.Text,
            ReplaceText: txt_batch_replace.Text,
            MatchCase: chk_batch_match_case.IsChecked == true);

        _currentBatchPreview = FileRenameService.BuildBatchPreview(_batchFilePaths, options);
        var rows = _currentBatchPreview.Select(item =>
        {
            string status = item.ValidationError is not null
                ? $"Error: {item.ValidationError}"
                : item.WillChange
                    ? "Ready"
                    : "Unchanged";
            return new BatchPreviewRow(item.OldPath, item.OldFileName, item.NewFileName, status);
        }).ToList();

        dg_batch_preview.ItemsSource = rows;

        int readyCount = _currentBatchPreview.Count(i => i.WillChange && i.ValidationError is null);
        int errorCount = _currentBatchPreview.Count(i => i.ValidationError is not null);
        lbl_batch_summary.Text = errorCount > 0
            ? $"{readyCount} ready • {errorCount} error(s)"
            : $"{readyCount} file(s) will be renamed";

        btn_rename_confirm.Content = readyCount > 0 ? $"Rename ({readyCount})" : "Rename";
        btn_rename_confirm.IsEnabled = readyCount > 0 && errorCount == 0;
    }

    private void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        if (!_isBatchMode)
        {
            string trimmed = txt_single_new_name.Text.Trim();
            if (_singleFilePath is null || FileRenameService.ValidateNewFileName(_singleFilePath, trimmed) is not null)
            {
                return;
            }
            SingleNewFileName = trimmed;
        }
        else
        {
            BatchItemsToRename = _currentBatchPreview
                .Where(i => i.WillChange && i.ValidationError is null)
                .ToList();
            if (BatchItemsToRename.Count == 0)
            {
                return;
            }
        }

        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            DialogResult = false;
        }
    }
}
