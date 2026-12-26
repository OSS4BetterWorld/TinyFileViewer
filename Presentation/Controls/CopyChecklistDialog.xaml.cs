using System.Windows;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Controls;

public partial class CopyChecklistDialog : Window
{
    public sealed record TargetGroupOption(string WorkspaceId, string GroupId, string DisplayName);

    public TargetGroupOption? SelectedTarget => cmb_copy_cl_target.SelectedItem as TargetGroupOption;
    public bool ResetDoneStatus => chk_copy_cl_reset_done.IsChecked == true;

    public CopyChecklistDialog(
        string checklistName,
        IReadOnlyList<TargetGroupOption> targets)
    {
        InitializeComponent();
        lbl_copy_cl_header.Text = $"Copy '{checklistName}' to:";
        cmb_copy_cl_target.ItemsSource = targets;
        if (targets.Count > 0)
        {
            cmb_copy_cl_target.SelectedIndex = 0;
        }
        btn_copy_cl_confirm.IsEnabled = targets.Count > 0;
    }

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        if (SelectedTarget is null) return;
        DialogResult = true;
    }
}
