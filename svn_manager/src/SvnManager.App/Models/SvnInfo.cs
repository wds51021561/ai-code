namespace SvnManager.App.Models;

public sealed class SvnInfo
{
    public string Path { get; init; } = string.Empty;

    public string Url { get; init; } = string.Empty;

    public string RepositoryRoot { get; init; } = string.Empty;

    public string? RelativeUrl { get; init; }

    public long Revision { get; init; }

    public long LastChangedRevision { get; init; }

    public string? LastChangedAuthor { get; init; }

    public DateTimeOffset? LastChangedDate { get; init; }

    public string Kind { get; init; } = string.Empty;
}
