using CommunityToolkit.Mvvm.ComponentModel;
using SvnManager.App.Models;

namespace SvnManager.App.ViewModels;

public partial class StatusEntryViewModel : ObservableObject
{
    public StatusEntryViewModel(SvnStatusEntry model)
    {
        Model = model;
    }

    public SvnStatusEntry Model { get; }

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
