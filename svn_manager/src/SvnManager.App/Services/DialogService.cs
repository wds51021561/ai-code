using System.Windows;
using SvnManager.App.Models;
using SvnManager.App.Views;

namespace SvnManager.App.Services;

public sealed class DialogService : IDialogService
{
    private static Window? Owner => Application.Current?.MainWindow;

    public AddRepositoryRequest? ShowAddRepository()
    {
        var dialog = new AddRepositoryDialog();
        return Show(dialog) ? dialog.Result : null;
    }

    public SvnCredentials? ShowCredentials(string repositoryName, string? defaultUsername)
    {
        var dialog = new CredentialsDialog(repositoryName, defaultUsername);
        return Show(dialog) ? dialog.Result : null;
    }

    public bool Confirm(string title, string message) =>
        Owner is null
            ? MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes
            : MessageBox.Show(Owner, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public void ShowError(string title, string message) => ShowMessage(title, message, MessageBoxImage.Error);

    public void ShowInfo(string title, string message) => ShowMessage(title, message, MessageBoxImage.Information);

    public string? PromptText(string title, string label, string initialValue = "")
    {
        var dialog = new TextPromptDialog(title, label, initialValue);
        return Show(dialog) ? dialog.Result : null;
    }

    public AppSettings? ShowSettings(AppSettings current)
    {
        var dialog = new SettingsDialog(current);
        return Show(dialog) ? dialog.Result : null;
    }

    public FilterRulesResult? ShowFilterRules(FilterRulesRequest request)
    {
        var dialog = new FilterRulesDialog(request);
        return Show(dialog) ? dialog.Result : null;
    }

    public FilterRuleScope? ShowFilterRuleScope(
        string title,
        string message,
        IReadOnlyList<string> patterns,
        bool canAddToProject)
    {
        var dialog = new FilterRuleScopeDialog(title, message, patterns, canAddToProject);
        return Show(dialog) ? dialog.Result : null;
    }

    private static void ShowMessage(string title, string message, MessageBoxImage image)
    {
        if (Owner is null)
        {
            MessageBox.Show(message, title, MessageBoxButton.OK, image);
        }
        else
        {
            MessageBox.Show(Owner, message, title, MessageBoxButton.OK, image);
        }
    }

    private static bool Show(Window dialog)
    {
        if (Owner is not null && !ReferenceEquals(Owner, dialog))
        {
            dialog.Owner = Owner;
        }

        return dialog.ShowDialog() == true;
    }
}
