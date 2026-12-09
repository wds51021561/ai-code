using System.Windows;
using SvnManager.App.Services;

namespace SvnManager.App.Views;

public partial class FilterRuleScopeDialog : Window
{
    public FilterRuleScopeDialog(
        string title,
        string message,
        IReadOnlyList<string> patterns,
        bool canAddToProject)
    {
        InitializeComponent();

        Title = title;
        MessageText.Text = message;
        PatternBox.Text = string.Join(Environment.NewLine, patterns);

        if (!canAddToProject)
        {
            ProjectButton.IsEnabled = false;
            ProjectButton.ToolTip = "请先在左侧选择一个仓库";
            GlobalButton.Style = (Style)FindResource("PrimaryButton");
        }
        else
        {
            ProjectButton.Style = (Style)FindResource("PrimaryButton");
        }
    }

    public FilterRuleScope? Result { get; private set; }

    private void OnGlobal(object sender, RoutedEventArgs e)
    {
        Result = FilterRuleScope.Global;
        DialogResult = true;
    }

    private void OnProject(object sender, RoutedEventArgs e)
    {
        Result = FilterRuleScope.Project;
        DialogResult = true;
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
