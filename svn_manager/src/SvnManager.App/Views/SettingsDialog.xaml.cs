using System.Globalization;
using System.Windows;
using Microsoft.Win32;
using SvnManager.App.Services;

namespace SvnManager.App.Views;

public partial class SettingsDialog : Window
{
    private readonly AppSettings _current;

    public SettingsDialog(AppSettings current)
    {
        InitializeComponent();
        _current = current;

        SvnPathBox.Text = current.SvnExePath ?? string.Empty;
        MergePathBox.Text = current.TortoiseMergePath ?? string.Empty;
        TimeoutBox.Text = current.TimeoutMinutes.ToString(CultureInfo.InvariantCulture);
        LogLimitBox.Text = current.LogEntryLimit.ToString(CultureInfo.InvariantCulture);
        AutoRefreshBox.Text = current.AutoRefreshSeconds.ToString(CultureInfo.InvariantCulture);
        TemplateBox.Text = current.CommitMessageTemplate;
        NightModeBox.IsChecked = current.NightMode;
    }

    public AppSettings? Result { get; private set; }

    private void OnBrowseSvn(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择 svn.exe",
            Filter = "svn.exe|svn.exe|可执行文件|*.exe",
        };

        if (dialog.ShowDialog(this) == true)
        {
            SvnPathBox.Text = dialog.FileName;
        }
    }

    private void OnBrowseMerge(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择 TortoiseMerge.exe",
            Filter = "TortoiseMerge.exe|TortoiseMerge.exe|可执行文件|*.exe",
        };

        if (dialog.ShowDialog(this) == true)
        {
            MergePathBox.Text = dialog.FileName;
        }
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        Result = new AppSettings
        {
            SvnExePath = NullIfEmpty(SvnPathBox.Text),
            TortoiseMergePath = NullIfEmpty(MergePathBox.Text),
            TimeoutMinutes = ParseInt(TimeoutBox.Text, _current.TimeoutMinutes, 1, 120),
            LogEntryLimit = ParseInt(LogLimitBox.Text, _current.LogEntryLimit, 10, 5000),
            AutoRefreshSeconds = ParseInt(AutoRefreshBox.Text, _current.AutoRefreshSeconds, 0, 86400),
            CommitMessageTemplate = TemplateBox.Text,
            ShowRemoteStatusByDefault = _current.ShowRemoteStatusByDefault,
            NightMode = NightModeBox.IsChecked == true,
        };

        if (Result.AutoRefreshSeconds > 0 && Result.AutoRefreshSeconds < 10)
        {
            Result.AutoRefreshSeconds = 10;
        }

        DialogResult = true;
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static int ParseInt(string text, int fallback, int min, int max) =>
        int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? Math.Clamp(value, min, max)
            : fallback;
}
