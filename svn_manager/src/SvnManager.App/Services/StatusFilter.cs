using System.IO;

namespace SvnManager.App.Services;

/// <summary>
/// 软件级（仅界面展示）状态过滤：按路径关键字与扩展名筛选，不修改 svn:ignore。
/// </summary>
public static class StatusFilter
{
    private static readonly char[] KeywordSeparators = [' ', '\t', ';', '|'];

    private static readonly char[] ExtensionSeparators = [',', ';', ' ', '\t', '|'];

    public static bool Matches(string path, string? keyword, string? extensionFilter)
    {
        if (!MatchesKeyword(path, keyword))
        {
            return false;
        }

        var extensions = ParseExtensions(extensionFilter);
        if (extensions.Count == 0)
        {
            return true;
        }

        return extensions.Contains(Path.GetExtension(path));
    }

    public static bool IsGitIgnoreFile(string path)
    {
        var name = Path.GetFileName(path.Replace('\\', '/'));
        return string.Equals(name, ".gitignore", StringComparison.OrdinalIgnoreCase);
    }

    public static bool MatchesKeyword(string path, string? keyword)
    {
        var text = keyword?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return true;
        }

        var normalizedPath = path.Replace('/', '\\');
        foreach (var token in text.Split(
                     KeywordSeparators,
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!normalizedPath.Contains(token.Replace('/', '\\'), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    public static IReadOnlySet<string> ParseExtensions(string? extensionFilter)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var text = extensionFilter?.Trim();
        if (string.IsNullOrEmpty(text) || text == "*")
        {
            return result;
        }

        foreach (var token in text.Split(
                     ExtensionSeparators,
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            result.Add(NormalizeExtension(token));
        }

        return result;
    }

    public static string NormalizeExtension(string? token)
    {
        var text = token?.Trim() ?? string.Empty;
        if (text.StartsWith("*.", StringComparison.Ordinal))
        {
            text = text[1..];
        }
        else if (text.StartsWith('*'))
        {
            text = text[1..];
        }

        if (text.Equals("noext", StringComparison.OrdinalIgnoreCase)
            || text.Equals("none", StringComparison.OrdinalIgnoreCase)
            || text == "无扩展名"
            || text == "(无扩展名)")
        {
            return string.Empty;
        }

        if (text.Length > 0 && text[0] != '.')
        {
            text = "." + text;
        }

        return text.ToLowerInvariant();
    }
}
