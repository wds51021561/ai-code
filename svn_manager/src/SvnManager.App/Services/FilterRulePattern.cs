namespace SvnManager.App.Services;

/// <summary>
/// 根据界面勾选项生成锚定到工作副本根目录的过滤规则。
/// </summary>
public static class FilterRulePattern
{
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
}
