using SvnManager.App.Models;

namespace SvnManager.App.Services;

/// <summary>
/// 将全局过滤规则、项目过滤规则、项目根目录 .gitignore 以及两层排除规则合并后的界面过滤器。
/// 基础规则按 .gitignore 语义顺序匹配（后匹配覆盖先匹配）；
/// 排除规则最后生效，命中后强制显示，可重新包含被忽略目录下的文件。
/// </summary>
public sealed class FilterRuleMatcher
{
    public static FilterRuleMatcher Empty { get; } = new(GitIgnoreMatcher.Empty, GitIgnoreMatcher.Empty, []);

    private readonly GitIgnoreMatcher _filters;
    private readonly GitIgnoreMatcher _exclusions;
    private readonly IReadOnlyList<string> _exclusionPatterns;

    private FilterRuleMatcher(
        GitIgnoreMatcher filters,
        GitIgnoreMatcher exclusions,
        IReadOnlyList<string> exclusionPatterns)
    {
        _filters = filters;
        _exclusions = exclusions;
        _exclusionPatterns = exclusionPatterns;
    }

    public bool HasRules => _filters.HasRules || _exclusions.HasRules;

    /// <summary>是否存在排除规则。存在时展开未追踪目录不能提前剪枝被忽略目录。</summary>
    public bool HasExclusions => _exclusions.HasRules;

    public static FilterRuleMatcher Create(
        string workingCopyRoot,
        FilterRuleConfig globalRules,
        FilterRuleConfig projectRules)
    {
        // 合并顺序固定：全局过滤 → 项目过滤 → .gitignore，后匹配覆盖先匹配。
        var filterLines = new List<string>();
        filterLines.AddRange(globalRules.FilterRules ?? []);
        filterLines.AddRange(projectRules.FilterRules ?? []);
        filterLines.AddRange(GitIgnoreMatcher.ReadLines(workingCopyRoot));

        // 排除规则最后生效：全局排除 → 项目排除。
        var exclusionLines = new List<string>();
        exclusionLines.AddRange(NormalizeExclusions(globalRules.ExclusionRules ?? []));
        exclusionLines.AddRange(NormalizeExclusions(projectRules.ExclusionRules ?? []));

        return new FilterRuleMatcher(
            GitIgnoreMatcher.Parse(filterLines),
            GitIgnoreMatcher.Parse(exclusionLines),
            exclusionLines);
    }

    public bool IsIgnored(string relativePath, bool isDirectory = false)
    {
        if (!HasRules)
        {
            return false;
        }

        if (_exclusions.HasRules && _exclusions.IsIgnored(relativePath, isDirectory))
        {
            return false;
        }

        return _filters.HasRules && _filters.IsIgnored(relativePath, isDirectory);
    }

    /// <summary>
    /// 判断某个目录下是否可能出现被排除规则重新包含的文件，用于展开未追踪目录时安全剪枝。
    /// 含通配符或仅文件名的规则按“可能匹配任意层级”保守处理。
    /// </summary>
    public bool MayContainExcluded(string relativeDirectory)
    {
        if (_exclusionPatterns.Count == 0)
        {
            return false;
        }

        var directory = relativeDirectory.Replace('\\', '/').Trim('/');
        if (directory.Length == 0)
        {
            return true;
        }

        foreach (var rawPattern in _exclusionPatterns)
        {
            var pattern = rawPattern.StartsWith('/') ? rawPattern[1..] : rawPattern;
            if (pattern.EndsWith('/'))
            {
                pattern = pattern[..^1];
            }

            if (pattern.Length == 0
                || !pattern.Contains('/')
                || pattern.IndexOfAny(['*', '?', '[']) >= 0)
            {
                return true;
            }

            if (pattern.Equals(directory, StringComparison.OrdinalIgnoreCase)
                || pattern.StartsWith(directory + "/", StringComparison.OrdinalIgnoreCase)
                || directory.StartsWith(pattern + "/", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<string> NormalizeExclusions(IEnumerable<string> rules)
    {
        foreach (var rawLine in rules)
        {
            var line = rawLine.TrimEnd();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            // 排除规则本身即“重新显示”，去掉行首 ! 避免被解析成双重取反。
            var text = line.StartsWith('!') ? line[1..] : line;
            if (text.Length > 0)
            {
                yield return text;
            }
        }
    }
}
