using SvnManager.App.Models;

namespace SvnManager.App.Services;

public interface IDialogService
{
    AddRepositoryRequest? ShowAddRepository();

    SvnCredentials? ShowCredentials(string repositoryName, string? defaultUsername);

    bool Confirm(string title, string message);

    void ShowError(string title, string message);

    void ShowInfo(string title, string message);

    string? PromptText(string title, string label, string initialValue = "");

    AppSettings? ShowSettings(AppSettings current);

    FilterRulesResult? ShowFilterRules(FilterRulesRequest request);

    FilterRuleScope? ShowFilterRuleScope(
        string title,
        string message,
        IReadOnlyList<string> patterns,
        bool canAddToProject);
}

public enum FilterRuleScope
{
    Global,
    Project,
}

public sealed record AddRepositoryRequest(string Name, string WorkingCopyPath, string? Username);

public sealed record FilterRulesRequest(
    string? RepositoryName,
    string? WorkingCopyRoot,
    FilterRuleConfig GlobalRules,
    FilterRuleConfig ProjectRules);

public sealed record FilterRulesResult(FilterRuleConfig GlobalRules, FilterRuleConfig ProjectRules);
