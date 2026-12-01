using SvnManager.App.Models;

namespace SvnManager.App.ViewModels;

public sealed class LogItemViewModel(SvnLogEntry model)
{
    public SvnLogEntry Model { get; } = model;

    public long Revision => Model.Revision;

    public string RevisionText => $"r{Model.Revision}";

    public string Author => string.IsNullOrWhiteSpace(Model.Author) ? "(未知)" : Model.Author;

    public string DateText => Model.Date?.LocalDateTime.ToString("yyyy-MM-dd HH:mm") ?? string.Empty;

    public string Summary => Model.Summary;

    public string Message => string.IsNullOrWhiteSpace(Model.Message) ? "(无提交说明)" : Model.Message;

    public IReadOnlyList<SvnChangedPath> ChangedPaths => Model.ChangedPaths;

    public string ChangedPathText =>
        string.Join("  ", Model.ChangedPaths.Select(p => $"[{p.ActionText}] {p.Path}"));
}
