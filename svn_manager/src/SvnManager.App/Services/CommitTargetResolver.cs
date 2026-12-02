using System.IO;

namespace SvnManager.App.Services;

/// <summary>
/// 提交新目录中的文件时，SVN 要求把该文件的已调度新增（A）的父目录一起提交，
/// 否则会报 E200009: '...rpa' is not known to exist in the repository and is not part of the commit...
/// </summary>
public static class CommitTargetResolver
{
    public static IReadOnlyList<string> IncludeAddedParentDirectories(
        IEnumerable<string> targets,
        IEnumerable<string> addedDirectoryPaths,
        string workingCopyRoot)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var target in targets)
        {
            if (seen.Add(Path.GetFullPath(target)))
            {
                result.Add(target);
            }
        }

        var addedDirectories = addedDirectoryPaths
            .Select(Path.GetFullPath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (addedDirectories.Count == 0)
        {
            return result;
        }

        var root = Path.GetFullPath(workingCopyRoot)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        for (var index = 0; index < result.Count; index++)
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(result[index]));
            while (!string.IsNullOrEmpty(directory)
                && !string.Equals(directory, root, StringComparison.OrdinalIgnoreCase))
            {
                if (addedDirectories.Contains(directory) && seen.Add(directory))
                {
                    result.Add(directory);
                }

                directory = Path.GetDirectoryName(directory);
            }
        }

        return result;
    }
}
