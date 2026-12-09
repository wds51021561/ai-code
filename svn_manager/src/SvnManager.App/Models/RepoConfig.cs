namespace SvnManager.App.Models;

public sealed class RepoConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Name { get; set; } = string.Empty;

    public string WorkingCopyPath { get; set; } = string.Empty;

    public string Url { get; set; } = string.Empty;

    public string? Group { get; set; }

    public string? Username { get; set; }

    /// <summary>项目级过滤规则，存储在工具配置中，不写入工作副本。</summary>
    public FilterRuleConfig Filter { get; set; } = new();
}
