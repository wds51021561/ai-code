using SvnManager.App.Models;

namespace SvnManager.App.Services;

/// <summary>全局过滤规则存储（%APPDATA%\SvnManager\filter-rules.json）。</summary>
public sealed class FilterRuleStore(AppPaths paths)
{
    public FilterRuleConfig Load() =>
        JsonFileStore.Load(paths.FilterRulesFile, () => new FilterRuleConfig());

    public void Save(FilterRuleConfig rules) =>
        JsonFileStore.Save(paths.FilterRulesFile, rules);
}
