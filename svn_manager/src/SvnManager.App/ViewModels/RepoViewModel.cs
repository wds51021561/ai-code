using CommunityToolkit.Mvvm.ComponentModel;
using SvnManager.App.Models;

namespace SvnManager.App.ViewModels;

public partial class RepoViewModel : ObservableObject
{
    public RepoViewModel(RepoConfig config)
    {
        Config = config;
    }

    public RepoConfig Config { get; }

    public string Id => Config.Id;

    public string Name => Config.Name;

    public string WorkingCopyPath => Config.WorkingCopyPath;

    public string Url => Config.Url;

    [ObservableProperty]
    private long _revision;

    [ObservableProperty]
    private int _pendingCount;

    [ObservableProperty]
    private int _conflictCount;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    public string RevisionText => Revision > 0 ? $"r{Revision}" : "r-";

    public string Summary
    {
        get
        {
            if (ConflictCount > 0)
            {
                return $"{PendingCount} 待提交 · {ConflictCount} 冲突";
            }

            return PendingCount > 0 ? $"{PendingCount} 待提交" : "无本地修改";
        }
    }

    public bool HasConflict => ConflictCount > 0;

    partial void OnRevisionChanged(long value) => OnPropertyChanged(nameof(RevisionText));

    partial void OnPendingCountChanged(int value) => OnPropertyChanged(nameof(Summary));

    partial void OnConflictCountChanged(int value)
    {
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(HasConflict));
    }
}
