using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using SvnManager.App.Models;

namespace SvnManager.App.ViewModels;

public partial class StatusEntryViewModel : ObservableObject
{
    public StatusEntryViewModel(SvnStatusEntry model, bool isFilteredByRules = false, bool isDirectory = false)
    {
        Model = model;
        IsFilteredByRules = isFilteredByRules;
        IsDirectory = isDirectory;
    }

    public SvnStatusEntry Model { get; }

    /// <summary>是否命中全局/项目过滤规则或工作副本根目录 .gitignore（仅用于界面过滤）。</summary>
    public bool IsFilteredByRules { get; }

    /// <summary>是否为文件夹，文件状态列表不展示文件夹条目。</summary>
    public bool IsDirectory { get; }

    [ObservableProperty]
    private bool _isSelected;

    public string FullPath => Model.Path;

    public string RelativePath => Model.RelativePath;

    /// <summary>文件名（不含目录）。</summary>
    public string FileName => Path.GetFileName(RelativePath);

    /// <summary>文件所在目录（相对工作副本根目录，不含文件名）。</summary>
    public string DirectoryPath => Path.GetDirectoryName(RelativePath) ?? string.Empty;

    public string StatusText => Model.StatusText;

    public SvnStatusKind Kind => Model.ItemStatus;

    public bool IsConflicted => Model.IsConflicted;

    public bool CanCommit => Model.CanCommit;

    public bool IsUnversioned => Model.IsUnversioned;

    public bool IsMissing => Model.IsMissing;

    public string RevisionText => Model.Revision?.ToString() ?? string.Empty;
}
