using System.IO;
using System.Text;

namespace SvnManager.App.Services;

/// <summary>
/// 将界面勾选的文件/目录追加到工作副本根目录的 .gitignore。
/// </summary>
public static class GitIgnoreFile
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public static string GetPath(string workingCopyRoot) =>
        Path.Combine(workingCopyRoot, ".gitignore");

    public static string BuildPattern(string relativePath, bool isDirectory)
    {
        var normalized = relativePath.Replace('\\', '/');
        var isAbsolute = normalized.StartsWith("//", StringComparison.Ordinal)
            || (normalized.Length >= 2 && normalized[1] == ':');
        if (isAbsolute)
        {
            return string.Empty;
        }

        var path = normalized.Trim('/');
        if (path.Length == 0
            || path == ".."
            || path.StartsWith("../", StringComparison.Ordinal))
        {
            return string.Empty;
        }

        return "/" + path + (isDirectory ? "/" : string.Empty);
    }

    public static int AddPatterns(string workingCopyRoot, IEnumerable<string> patterns)
    {
        var path = GetPath(workingCopyRoot);
        var existing = File.Exists(path) ? File.ReadAllText(path) : string.Empty;

        var known = existing
            .Split('\n')
            .Select(line => line.TrimEnd('\r'))
            .ToHashSet(StringComparer.Ordinal);

        var additions = new List<string>();
        foreach (var pattern in patterns)
        {
            var text = pattern.Replace("\r", string.Empty).Replace("\n", string.Empty);
            if (text.Length > 0 && known.Add(text))
            {
                additions.Add(text);
            }
        }

        if (additions.Count == 0)
        {
            return 0;
        }

        var newline = existing.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var builder = new StringBuilder(existing);
        if (existing.Length > 0 && !existing.EndsWith('\n'))
        {
            builder.Append(newline);
        }

        foreach (var addition in additions)
        {
            builder.Append(addition).Append(newline);
        }

        File.WriteAllText(path, builder.ToString(), Utf8NoBom);
        return additions.Count;
    }
}
