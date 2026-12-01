namespace SvnManager.App.Models;

public sealed class SvnChangedPath
{
    public string Action { get; init; } = string.Empty;

    public string Path { get; init; } = string.Empty;

    public string? CopyFromPath { get; init; }

    public long? CopyFromRevision { get; init; }

    public string ActionText => Action switch
    {
        "A" => "新增",
        "M" => "修改",
        "D" => "删除",
        "R" => "替换",
        _ => Action,
    };
}

public sealed class SvnLogEntry
{
    public long Revision { get; init; }

    public string Author { get; init; } = string.Empty;

    public DateTimeOffset? Date { get; init; }

    public string Message { get; init; } = string.Empty;

    public IReadOnlyList<SvnChangedPath> ChangedPaths { get; init; } = [];

    public string Summary
    {
        get
        {
            var firstLine = Message.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            return string.IsNullOrWhiteSpace(firstLine) ? "(无提交说明)" : firstLine.Trim();
        }
    }
}
