using CommunityToolkit.Mvvm.ComponentModel;
using SvnManager.App.Models;

namespace SvnManager.App.ViewModels;

public partial class StatusEntryViewModel : ObservableObject
{
    public StatusEntryViewModel(SvnStatusEntry model, bool isIgnoredByGit = false, bool isDirectory = false)
    {
        Model = model;
        IsIgnoredByGit = isIgnoredByGit;
        IsDirectory = isDirectory;
    }

    public SvnStatusEntry Model { get; }

    /// <summary>是否命中工作副本根目录 .gitignore（仅用于界面过滤）。</summary>
    public bool IsIgnoredByGit { get; }

    /// <summary>是否为文件夹，文件状态列表不展示文件夹条目。</summary>
    public bool IsDirectory { get; }

    [ObservableProperty]
    private bool _isSelected;

    public string FullPath => Model.Path;

    public string RelativePath => Model.RelativePath;

    public string StatusText => Model.StatusText;

    public SvnStatusKind Kind => Model.ItemStatus;

    public bool IsConflicted => Model.IsConflicted;

    public bool CanCommit => Model.CanCommit;

    public bool IsUnversioned => Model.IsUnversioned;

    public bool IsMissing => Model.IsMissing;

    public string RevisionText => Model.Revision?.ToString() ?? string.Empty;
}
