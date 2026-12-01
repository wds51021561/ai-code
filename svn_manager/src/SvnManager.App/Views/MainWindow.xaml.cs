using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SvnManager.App.ViewModels;

namespace SvnManager.App.Views;

public partial class MainWindow : Window
{
    private bool _syncingStatusSelection;

    public MainWindow()
    {
        InitializeComponent();
    }

    /// <summary>两个列表共享同一个当前选中项，切换列表时清空另一块的选中行。</summary>
    private void StatusGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingStatusSelection
            || sender is not DataGrid grid
            || grid.SelectedItem is not StatusEntryViewModel entry)
        {
            return;
        }

        var other = ReferenceEquals(grid, TrackedStatusGrid) ? UntrackedStatusGrid : TrackedStatusGrid;
        _syncingStatusSelection = true;
        try
        {
            if (other.SelectedItem is not null)
            {
                other.SelectedItem = null;
            }

            if (DataContext is MainViewModel viewModel)
            {
                viewModel.SelectedStatusEntry = entry;
            }
        }
        finally
        {
            _syncingStatusSelection = false;
        }
    }

    /// <summary>
    /// 列表视图支持按住鼠标拖动框选多行；此时点击任意已框选行的勾选框，
    /// 会把框选范围内的文件一次性勾选/取消勾选。
    /// </summary>
    private void StatusCheckBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not CheckBox { DataContext: StatusEntryViewModel entry })
        {
            return;
        }

        var grid = FindAncestor<DataGrid>(sender as DependencyObject);
        if (grid is null)
        {
            return;
        }

        var selected = grid.SelectedItems
            .OfType<StatusEntryViewModel>()
            .ToList();

        if (selected.Count <= 1
            || !selected.Contains(entry))
        {
            return;
        }

        var next = !entry.IsSelected;
        foreach (var item in selected)
        {
            item.IsSelected = next;
        }

        e.Handled = true;
    }

    /// <summary>双击文件列表中的文件行，打开该文件的差异比较。</summary>
    private void StatusGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        var source = e.OriginalSource as DependencyObject;
        if (FindAncestor<CheckBox>(source) is not null)
        {
            return;
        }

        var row = FindAncestor<DataGridRow>(source);
        if (row?.Item is not StatusEntryViewModel entry
            || DataContext is not MainViewModel viewModel)
        {
            return;
        }

        viewModel.SelectedStatusEntry = entry;
        viewModel.OpenDiffForEntry(entry);
        e.Handled = true;
    }

    /// <summary>双击提交日志中的版本行，打开该版本相对上一版本的差异。</summary>
    private void LogGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        var row = FindAncestor<DataGridRow>(e.OriginalSource as DependencyObject);
        if (row?.Item is not LogItemViewModel log
            || DataContext is not MainViewModel viewModel)
        {
            return;
        }

        viewModel.SelectedLogEntry = log;
        viewModel.OpenRevisionDiffFor(log);
        e.Handled = true;
    }

    /// <summary>双击文件树中的文件节点，打开该文件的差异比较。</summary>
    private void StatusTree_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        var source = e.OriginalSource as DependencyObject;
        if (FindAncestor<CheckBox>(source) is not null)
        {
            return;
        }

        var item = FindAncestor<TreeViewItem>(source);
        if (item?.DataContext is not StatusTreeNodeViewModel { Entry: { } entry }
            || DataContext is not MainViewModel viewModel)
        {
            return;
        }

        viewModel.SelectedStatusEntry = entry;
        viewModel.OpenDiffForEntry(entry);
        e.Handled = true;
    }

    private void StatusTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (DataContext is MainViewModel viewModel)
        {
            viewModel.SelectedStatusEntry = (e.NewValue as StatusTreeNodeViewModel)?.Entry;
        }
    }

    private static T? FindAncestor<T>(DependencyObject? source) where T : DependencyObject
    {
        while (source is not null)
        {
            if (source is T match)
            {
                return match;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return null;
    }
}
