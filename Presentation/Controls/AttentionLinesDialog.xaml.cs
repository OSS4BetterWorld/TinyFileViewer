using System.IO;
using System.Windows;
using Microsoft.Win32;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Controls;

public partial class AttentionLinesDialog : Window
{
    private readonly string _currentFilePath;
    private readonly string _fileNameKey;

    public TextAttentionConfig ResultConfig { get; private set; } = new();

    public AttentionLinesDialog(string currentFilePath, TextAttentionConfig currentConfig)
    {
        InitializeComponent();
        _currentFilePath = currentFilePath;
        _fileNameKey = TextAttentionService.GetFileNameKey(currentFilePath);

        lbl_attn_dialog_title.Text = $"Attention Lines — {_fileNameKey}";
        txt_attn_lines.Text = TextAttentionService.FormatLineNumbersSpec(currentConfig.AttentionLines);
        txt_attn_source.Text = currentConfig.SourceFilePath ?? string.Empty;

        Loaded += (_, _) =>
        {
            txt_attn_lines.Focus();
            txt_attn_lines.SelectAll();
        };
    }

    private void OnBrowseSourceClick(object sender, RoutedEventArgs e)
    {
        string initialDir = Path.GetDirectoryName(_currentFilePath) ?? Environment.CurrentDirectory;
        var dialog = new OpenFileDialog
        {
            Title = $"Select Source File ({_fileNameKey})",
            InitialDirectory = Directory.Exists(initialDir) ? initialDir : Environment.CurrentDirectory,
            Filter = $"Matching Name ({_fileNameKey})|{_fileNameKey}|All Files (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) == true)
        {
            txt_attn_source.Text = dialog.FileName;
        }
    }

    private void OnUseCurrentClick(object sender, RoutedEventArgs e)
    {
        txt_attn_source.Text = _currentFilePath;
    }

    private void OnClearSourceClick(object sender, RoutedEventArgs e)
    {
        txt_attn_source.Text = string.Empty;
    }

    private void OnClearLinesClick(object sender, RoutedEventArgs e)
    {
        txt_attn_lines.Text = string.Empty;
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        string source = txt_attn_source.Text.Trim();
        if (!string.IsNullOrEmpty(source) && !File.Exists(source))
        {
            MessageBox.Show(
                this,
                $"Source file does not exist:\n{source}",
                "Invalid Source File",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        ResultConfig = new TextAttentionConfig
        {
            AttentionLines = TextAttentionService.ParseLineNumbersSpec(txt_attn_lines.Text),
            SourceFilePath = string.IsNullOrEmpty(source) ? null : Path.GetFullPath(source)
        };
        DialogResult = true;
    }
}
