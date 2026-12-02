using System.IO;
using SvnManager.App.Models;

namespace SvnManager.App.Services;

/// <summary>
/// 将 svn status 返回的「未纳入版本控制的目录」展开为目录内的文件。
/// svn status 默认不会递归列出未版本控制目录里的内容，只会返回一条目录记录；
/// 状态列表又不显示文件夹，因此不展开时「未追踪文件」会一直是空的。
/// </summary>
public static class UnversionedStatusExpander
{
    private static readonly HashSet<string> SkippedDirectoryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".svn",
        ".git",
        ".hg",
        ".bzr",
    };

    public static IReadOnlyList<SvnStatusEntry> Expand(
        IEnumerable<SvnStatusEntry> statuses,
        string workingCopyRoot,
        GitIgnoreMatcher gitIgnore)
    {
        var result = new List<SvnStatusEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var status in statuses)
        {
            if (!status.IsUnversioned || !Directory.Exists(status.Path))
            {
                if (seen.Add(status.Path))
                {
                    result.Add(status);
                }

                continue;
            }

            if (IsIgnored(gitIgnore, workingCopyRoot, status.Path, isDirectory: true))
            {
                continue;
            }

            foreach (var file in EnumerateFiles(status.Path, workingCopyRoot, gitIgnore))
            {
                if (!seen.Add(file))
                {
                    continue;
                }

                result.Add(new SvnStatusEntry
                {
                    Path = file,
                    RelativePath = Path.GetRelativePath(workingCopyRoot, file),
                    ItemStatus = SvnStatusKind.Unversioned,
                    PropsStatus = SvnStatusKind.None,
                });
            }
        }

        return result
            .OrderBy(entry => entry.RelativePath, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IEnumerable<string> EnumerateFiles(
        string directory,
        string workingCopyRoot,
        GitIgnoreMatcher gitIgnore)
    {
        string[] files;
        try
        {
            files = Directory.GetFiles(directory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            files = [];
        }

        foreach (var file in files)
        {
            yield return file;
        }

        string[] directories;
        try
        {
            directories = Directory.GetDirectories(directory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            directories = [];
        }

        foreach (var child in directories)
        {
            if (SkippedDirectoryNames.Contains(Path.GetFileName(child)))
            {
                continue;
            }

            if (IsIgnored(gitIgnore, workingCopyRoot, child, isDirectory: true))
            {
                continue;
            }

            FileAttributes attributes;
            try
            {
                attributes = File.GetAttributes(child);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            // 不跟随 junction/symlink，避免重复文件和循环目录
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                continue;
            }

            foreach (var file in EnumerateFiles(child, workingCopyRoot, gitIgnore))
            {
                yield return file;
            }
        }
    }

    private static bool IsIgnored(
        GitIgnoreMatcher gitIgnore,
        string workingCopyRoot,
        string path,
        bool isDirectory)
    {
        if (!gitIgnore.HasRules)
        {
            return false;
        }

        var relativePath = Path.GetRelativePath(workingCopyRoot, path);
        return !relativePath.StartsWith("..", StringComparison.Ordinal)
            && gitIgnore.IsIgnored(relativePath, isDirectory);
    }
}
