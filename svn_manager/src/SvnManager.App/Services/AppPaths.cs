using System.IO;

namespace SvnManager.App.Services;

public sealed class AppPaths
{
    public AppPaths(string? root = null)
    {
        Root = root ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SvnManager");
        Directory.CreateDirectory(Root);
    }

    public string Root { get; }

    public string RepositoriesFile => Path.Combine(Root, "repositories.json");

    public string SettingsFile => Path.Combine(Root, "settings.json");

    public string CredentialsFile => Path.Combine(Root, "credentials.dat");

    public string LogCacheFile => Path.Combine(Root, "logs.json");

    public string CommitHistoryFile => Path.Combine(Root, "commit-history.json");

    public string FilterRulesFile => Path.Combine(Root, "filter-rules.json");

    public string TempDirectory => EnsureDirectory(Path.Combine(Root, "temp"));

    private static string EnsureDirectory(string path)
    {
        Directory.CreateDirectory(path);
        return path;
    }
}
