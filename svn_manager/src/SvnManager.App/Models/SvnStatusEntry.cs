namespace SvnManager.App.Models;

public enum SvnStatusKind
{
    None,
    Added,
    Conflicted,
    Deleted,
    Ignored,
    Modified,
    Replaced,
    External,
    Unversioned,
    Missing,
    Incomplete,
    Merged,
    Obstructed,
    PropertyModified,
    Unknown,
}

public sealed class SvnStatusEntry
{
    public required string Path { get; init; }

    public required string RelativePath { get; init; }

    public SvnStatusKind ItemStatus { get; init; } = SvnStatusKind.None;

    public SvnStatusKind PropsStatus { get; init; } = SvnStatusKind.None;

    public string? CopyFromUrl { get; init; }

    public long? Revision { get; init; }

    public bool IsConflicted => ItemStatus is SvnStatusKind.Conflicted or SvnStatusKind.Obstructed;

    public bool IsUnversioned => ItemStatus is SvnStatusKind.Unversioned;

    public bool IsMissing => ItemStatus is SvnStatusKind.Missing;

    public bool CanCommit => ItemStatus is SvnStatusKind.Added or SvnStatusKind.Modified
        or SvnStatusKind.Deleted or SvnStatusKind.Replaced or SvnStatusKind.Conflicted;

    public string StatusText => ItemStatus switch
    {
        SvnStatusKind.Added => "新增",
        SvnStatusKind.Conflicted => "冲突",
        SvnStatusKind.Deleted => "删除",
        SvnStatusKind.Ignored => "已忽略",
        SvnStatusKind.Modified => "修改",
        SvnStatusKind.Replaced => "替换",
        SvnStatusKind.External => "外部",
        SvnStatusKind.Unversioned => "未纳入",
        SvnStatusKind.Missing => "缺失",
        SvnStatusKind.Incomplete => "不完整",
        SvnStatusKind.Merged => "已合并",
        SvnStatusKind.Obstructed => "阻塞",
        SvnStatusKind.PropertyModified => "属性修改",
        _ => "正常",
    };

    public static SvnStatusKind Parse(string? value) => (value ?? string.Empty).ToLowerInvariant() switch
    {
        "added" => SvnStatusKind.Added,
        "conflicted" => SvnStatusKind.Conflicted,
        "deleted" => SvnStatusKind.Deleted,
        "ignored" => SvnStatusKind.Ignored,
        "modified" => SvnStatusKind.Modified,
        "replaced" => SvnStatusKind.Replaced,
        "external" => SvnStatusKind.External,
        "unversioned" => SvnStatusKind.Unversioned,
        "missing" => SvnStatusKind.Missing,
        "incomplete" => SvnStatusKind.Incomplete,
        "merged" => SvnStatusKind.Merged,
        "obstructed" => SvnStatusKind.Obstructed,
        "normal" => SvnStatusKind.None,
        "none" => SvnStatusKind.None,
        _ => SvnStatusKind.Unknown,
    };
}
