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
}

public sealed record AddRepositoryRequest(string Name, string WorkingCopyPath, string? Username);
