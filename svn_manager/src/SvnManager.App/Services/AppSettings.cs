namespace SvnManager.App.Services;

public sealed class AppSettings
{
    public string? SvnExePath { get; set; }

    public string? TortoiseMergePath { get; set; }

    public int LogEntryLimit { get; set; } = 100;

    public int AutoRefreshSeconds { get; set; }

    public int TimeoutMinutes { get; set; } = 10;

    public bool ShowRemoteStatusByDefault { get; set; }

    public string CommitMessageTemplate { get; set; } = string.Empty;

    /// <summary>夜间模式：使用 Fluent 深色主题。</summary>
    public bool NightMode { get; set; }

    public List<string> CommitHistory { get; set; } = [];
}

public sealed class SettingsStore(AppPaths paths)
{
    public AppSettings Load() => JsonFileStore.Load(paths.SettingsFile, () => new AppSettings());

    public void Save(AppSettings settings) => JsonFileStore.Save(paths.SettingsFile, settings);
}
