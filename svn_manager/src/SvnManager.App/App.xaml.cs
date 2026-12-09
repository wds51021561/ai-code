using System.Windows;
using System.Windows.Threading;
using SvnManager.App.Services;
using SvnManager.App.ViewModels;
using SvnManager.App.Views;

namespace SvnManager.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        var paths = new AppPaths();
        var settingsStore = new SettingsStore(paths);
        var repositoryStore = new RepoStore(paths);
        var filterRuleStore = new FilterRuleStore(paths);
        var credentialStore = new CredentialStore(paths);

        var cli = new SvnCli();
        var parser = new SvnXmlParser();
        var svn = new SvnRepositoryService(cli, parser, credentialStore, paths);
        var tortoise = new TortoiseIntegration(svn, paths);
        var dialogs = new DialogService();

        var viewModel = new MainViewModel(
            repositoryStore,
            settingsStore,
            filterRuleStore,
            credentialStore,
            svn,
            tortoise,
            paths,
            dialogs);

        var window = new MainWindow { DataContext = viewModel };
        MainWindow = window;
        window.Show();
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            e.Exception.Message,
            "SvnManager 发生未处理的异常",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }
}
