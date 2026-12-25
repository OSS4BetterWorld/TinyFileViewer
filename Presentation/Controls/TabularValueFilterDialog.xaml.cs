using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using TinyFileViewer.Application.Services;

namespace TinyFileViewer.Presentation.Controls;

public partial class TabularValueFilterDialog : Window
{
    public sealed class ValueFilterItem : INotifyPropertyChanged
    {
        private bool _isSelected;
        public string Value { get; init; } = string.Empty;
        public string DisplayLabel { get; init; } = string.Empty;
        public int Count { get; init; }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected == value) return;
                _isSelected = value;
                OnPropertyChanged();
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private readonly List<ValueFilterItem> _allItems;
    private List<ValueFilterItem> _visibleItems;

    public bool RemoveFilterRequested { get; private set; }
    public HashSet<string> SelectedValues { get; private set; } = new(StringComparer.OrdinalIgnoreCase);

    public TabularValueFilterDialog(
        string columnLabel,
        IReadOnlyList<TabularValueCount> valueCounts,
        IReadOnlySet<string>? preselectedValues = null)
    {
        InitializeComponent();
        lbl_vf_header.Text = $"Filter by '{columnLabel}' ({valueCounts.Count:N0} distinct values)";

        _allItems = valueCounts.Select(vc =>
        {
            var item = new ValueFilterItem
            {
                Value = vc.Value,
                DisplayLabel = vc.DisplayLabel,
                Count = vc.Count,
                IsSelected = preselectedValues is null || preselectedValues.Contains(vc.Value)
            };
            item.PropertyChanged += (_, _) => UpdateSummary();
            return item;
        }).ToList();

        _visibleItems = [.. _allItems];
        dg_vf_values.ItemsSource = _visibleItems;
        UpdateSummary();
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        string query = txt_vf_search.Text?.Trim() ?? string.Empty;
        _visibleItems = string.IsNullOrEmpty(query)
            ? [.. _allItems]
            : _allItems.Where(i => i.DisplayLabel.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        dg_vf_values.ItemsSource = _visibleItems;
        UpdateSummary();
    }

    private void OnSelectAllClick(object sender, RoutedEventArgs e)
    {
        foreach (var item in _visibleItems) item.IsSelected = true;
        UpdateSummary();
    }

    private void OnClearAllClick(object sender, RoutedEventArgs e)
    {
        foreach (var item in _visibleItems) item.IsSelected = false;
        UpdateSummary();
    }

    private void UpdateSummary()
    {
        int selectedCount = _allItems.Count(i => i.IsSelected);
        int selectedRows = _allItems.Where(i => i.IsSelected).Sum(i => i.Count);
        lbl_vf_summary.Text = $"{selectedCount:N0}/{_allItems.Count:N0} values ({selectedRows:N0} rows)";
    }

    private void OnRemoveFilterClick(object sender, RoutedEventArgs e)
    {
        RemoveFilterRequested = true;
        DialogResult = true;
    }

    private void OnApplyClick(object sender, RoutedEventArgs e)
    {
        SelectedValues = new HashSet<string>(
            _allItems.Where(i => i.IsSelected).Select(i => i.Value),
            StringComparer.OrdinalIgnoreCase);
        DialogResult = true;
    }
}
