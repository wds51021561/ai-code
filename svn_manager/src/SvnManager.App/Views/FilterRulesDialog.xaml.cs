using System.IO;
using System.Windows;
using SvnManager.App.Models;
using SvnManager.App.Services;

namespace SvnManager.App.Views;

public partial class FilterRulesDialog : Window
{
    public FilterRulesDialog(FilterRulesRequest request)
    {
        InitializeComponent();

        GlobalFilterBox.Text = Join(request.GlobalRules.FilterRules ?? []);
        GlobalExclusionBox.Text = Join(request.GlobalRules.ExclusionRules ?? []);
        ProjectFilterBox.Text = Join(request.ProjectRules.FilterRules ?? []);
        ProjectExclusionBox.Text = Join(request.ProjectRules.ExclusionRules ?? []);
        GitIgnorePreviewBox.Text = LoadGitIgnorePreview(request.WorkingCopyRoot);

        if (request.RepositoryName is null)
        {
            ProjectTab.IsEnabled = false;
            ProjectTab.Header = "项目规则（未选择仓库）";
        }
        else
        {
            ProjectTab.Header = $"项目规则（{request.RepositoryName}）";
        }
    }

    public FilterRulesResult? Result { get; private set; }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        Result = new FilterRulesResult(
            BuildConfig(GlobalFilterBox.Text, GlobalExclusionBox.Text),
            BuildConfig(ProjectFilterBox.Text, ProjectExclusionBox.Text));
        DialogResult = true;
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;

    private static string Join(IEnumerable<string> lines) =>
        string.Join(Environment.NewLine, lines);

    private static FilterRuleConfig BuildConfig(string filterText, string exclusionText) => new()
    {
        FilterRules = SplitLines(filterText),
        ExclusionRules = SplitLines(exclusionText),
    };

    private static List<string> SplitLines(string text) =>
        text.Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split('\n')
            .Select(line => line.TrimEnd())
            .Where(line => line.Length > 0)
            .ToList();

    private static string LoadGitIgnorePreview(string? workingCopyRoot)
    {
        if (string.IsNullOrWhiteSpace(workingCopyRoot))
        {
            return "（未选择仓库）";
        }

        try
        {
            var path = Path.Combine(workingCopyRoot, ".gitignore");
            return File.Exists(path) ? File.ReadAllText(path) : "（项目根目录没有 .gitignore）";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "（无法读取项目根目录 .gitignore）";
        }
    }
}
