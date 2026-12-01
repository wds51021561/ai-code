namespace SvnManager.App.Models;

public sealed class RepoConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Name { get; set; } = string.Empty;

    public string WorkingCopyPath { get; set; } = string.Empty;

    public string Url { get; set; } = string.Empty;

    public string? Group { get; set; }

    public string? Username { get; set; }
}
