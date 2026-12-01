using System.IO;
using Microsoft.Win32;

namespace SvnManager.App.Services;

public static class ToolLocator
{
    private const string TortoiseBin = @"C:\Program Files\TortoiseSVN\bin";

    public static string FindSvn(string? configured)
    {
        foreach (var candidate in Candidates(configured, "svn.exe"))
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return "svn.exe";
    }

    public static string? FindSvnVersion(string? svnExePath = null)
    {
        var svnExe = FindSvn(svnExePath);
        var directory = Path.GetDirectoryName(svnExe);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            var candidate = Path.Combine(directory, "svnversion.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return Candidates(null, "svnversion.exe").FirstOrDefault(File.Exists);
    }

    public static string? FindTortoiseMerge(string? configured) =>
        Candidates(configured, "TortoiseMerge.exe").FirstOrDefault(File.Exists);

    public static string? FindTortoiseProc() =>
        Candidates(null, "TortoiseProc.exe").FirstOrDefault(File.Exists);

    public static string? FindTortoiseUDiff() =>
        Candidates(null, "TortoiseUDiff.exe").FirstOrDefault(File.Exists);

    private static IEnumerable<string> Candidates(string? configured, string exeName)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            yield return configured;
        }

        var onPath = SearchPath(exeName);
        if (onPath is not null)
        {
            yield return onPath;
        }

        yield return Path.Combine(TortoiseBin, exeName);

        foreach (var fromRegistry in RegistryCandidates(exeName))
        {
            yield return fromRegistry;
        }
    }

    private static string? SearchPath(string exeName)
    {
        var pathVariable = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathVariable))
        {
            return null;
        }

        foreach (var directory in pathVariable.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var full = Path.Combine(directory.Trim('"'), exeName);
                if (File.Exists(full))
                {
                    return full;
                }
            }
            catch (ArgumentException)
            {
                // 忽略非法路径条目
            }
        }

        return null;
    }

    private static IEnumerable<string> RegistryCandidates(string exeName)
    {
        string? installPath = null;
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\TortoiseSVN");
            installPath = key?.GetValue("Directory") as string
                ?? key?.GetValue("InstallPath") as string;
        }
        catch (Exception)
        {
            // 注册表不可读时忽略
        }

        if (!string.IsNullOrWhiteSpace(installPath))
        {
            yield return Path.Combine(installPath, "bin", exeName);
            yield return Path.Combine(installPath, exeName);
        }
    }
}
