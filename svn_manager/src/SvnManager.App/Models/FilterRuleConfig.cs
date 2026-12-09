namespace SvnManager.App.Models;

/// <summary>
/// 一组界面过滤规则：过滤规则用于隐藏匹配项，排除规则用于重新显示匹配项。
/// 规则语法与 .gitignore 相同，一行一条。
/// </summary>
public sealed class FilterRuleConfig
{
    public List<string> FilterRules { get; set; } = [];

    public List<string> ExclusionRules { get; set; } = [];

    public FilterRuleConfig Clone() => new()
    {
        FilterRules = FilterRules is null ? [] : [.. FilterRules],
        ExclusionRules = ExclusionRules is null ? [] : [.. ExclusionRules],
    };

    /// <summary>追加过滤规则，返回实际新增条数；已存在的规则不会重复添加。</summary>
    public int AddFilterRules(IEnumerable<string> patterns)
    {
        FilterRules ??= [];
        var known = new HashSet<string>(FilterRules, StringComparer.Ordinal);
        var added = 0;
        foreach (var pattern in patterns)
        {
            if (pattern.Length > 0 && known.Add(pattern))
            {
                FilterRules.Add(pattern);
                added++;
            }
        }

        return added;
    }
}
