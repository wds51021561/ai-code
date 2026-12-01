using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using SvnManager.App.Models;

namespace SvnManager.App.ViewModels;

/// <summary>文件状态的树形视图节点：目录节点按相对路径分组，文件节点承载勾选状态。</summary>
public partial class StatusTreeNodeViewModel : ObservableObject
{
    private static readonly char[] PathSeparators = ['\\', '/'];

    private readonly StatusEntryViewModel? _entry;
    private readonly ObservableCollection<StatusTreeNodeViewModel> _children = [];

    private StatusTreeNodeViewModel(StatusEntryViewModel entry)
    {
        _entry = entry;
        Name = Path.GetFileName(entry.RelativePath);
        RelativePath = entry.RelativePath;
        entry.PropertyChanged += OnEntryPropertyChanged;
    }

    private StatusTreeNodeViewModel(string name, string relativePath, bool isGroup = false)
    {
        Name = name;
        RelativePath = relativePath;
        IsGroup = isGroup;
    }

    /// <summary>节点显示名称：文件为文件名，目录为目录名；压缩后的目录链以反斜杠拼接。</summary>
    public string Name { get; private set; }

    /// <summary>相对于工作副本根目录的路径。</summary>
    public string RelativePath { get; private set; }

    public bool IsDirectory => _entry is null;

    /// <summary>是否为「已追踪文件 / 未追踪文件」分组根节点。</summary>
    public bool IsGroup { get; }

    /// <summary>树节点图标（Segoe MDL2 Assets）。</summary>
    public string Glyph => IsDirectory ? "\uE8B7" : "\uE7C3";

    /// <summary>文件节点对应的状态项；目录节点为 null。</summary>
    public StatusEntryViewModel? Entry => _entry;

    public ObservableCollection<StatusTreeNodeViewModel> Children => _children;

    public string StatusText => _entry?.StatusText ?? $"{FileCount} 项";

    public string RevisionText => _entry?.RevisionText ?? string.Empty;

    public SvnStatusKind Kind => _entry?.Kind ?? SvnStatusKind.None;

    public bool IsConflicted => _entry?.IsConflicted == true;

    public string ToolTip => _entry?.FullPath ?? (RelativePath.Length > 0 ? RelativePath : Name);

    /// <summary>该节点下的文件数量，用于目录节点显示。</summary>
    public int FileCount => _entry is not null ? 1 : _children.Sum(child => child.FileCount);

    [ObservableProperty]
    private bool _isExpanded = true;

    /// <summary>目录节点支持三态勾选：勾选目录即勾选其下全部文件。</summary>
    public bool? IsChecked
    {
        get
        {
            if (_entry is not null)
            {
                return _entry.IsSelected;
            }

            if (_children.Count == 0)
            {
                return false;
            }

            var checkedCount = _children.Count(child => child.IsChecked == true);
            if (checkedCount == 0)
            {
                return false;
            }

            return checkedCount == _children.Count ? true : null;
        }
        set
        {
            var next = value == true;
            if (_entry is not null)
            {
                _entry.IsSelected = next;
                return;
            }

            foreach (var child in _children)
            {
                child.IsChecked = next;
            }
        }
    }

    /// <summary>文件节点的勾选状态变化时冒泡，供上级目录刷新三态显示。</summary>
    public event EventHandler? CheckStateChanged;

    /// <summary>按相对路径把状态项组织成目录树，目录在前、文件在后，并按名称排序。</summary>
    public static IReadOnlyList<StatusTreeNodeViewModel> Build(IEnumerable<StatusEntryViewModel> entries)
    {
        var root = new StatusTreeNodeViewModel(string.Empty, string.Empty);
        Populate(root, entries);
        return root._children.ToList();
    }

    /// <summary>构建「已追踪 / 未追踪」分组根节点，其下按目录组织文件。</summary>
    public static StatusTreeNodeViewModel BuildGroup(string name, IEnumerable<StatusEntryViewModel> entries)
    {
        var group = new StatusTreeNodeViewModel(name, string.Empty, isGroup: true);
        Populate(group, entries);
        return group;
    }

    private static void Populate(StatusTreeNodeViewModel root, IEnumerable<StatusEntryViewModel> entries)
    {
        foreach (var entry in entries)
        {
            var segments = entry.RelativePath.Split(PathSeparators, StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 0)
            {
                continue;
            }

            var current = root;
            for (var index = 0; index < segments.Length - 1; index++)
            {
                current = current.GetOrAddDirectory(segments[index]);
            }

            current.AddChild(new StatusTreeNodeViewModel(entry));
        }

        root.SortChildren();
        foreach (var node in root._children)
        {
            node.CompactDirectoryChains();
        }
    }

    /// <summary>解除对状态项和子节点事件的订阅，避免重建树时持有旧的视图模型。</summary>
    public void Detach()
    {
        CheckStateChanged = null;
        if (_entry is not null)
        {
            _entry.PropertyChanged -= OnEntryPropertyChanged;
            return;
        }

        foreach (var child in _children)
        {
            child.CheckStateChanged -= OnChildCheckStateChanged;
            child.Detach();
        }
    }

    private StatusTreeNodeViewModel GetOrAddDirectory(string name)
    {
        var existing = _children.FirstOrDefault(child =>
            child._entry is null
            && string.Equals(child.Name, name, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            return existing;
        }

        var relativePath = RelativePath.Length == 0
            ? name
            : Path.Combine(RelativePath, name);
        var directory = new StatusTreeNodeViewModel(name, relativePath);
        AddChild(directory);
        return directory;
    }

    private void AddChild(StatusTreeNodeViewModel child)
    {
        child.CheckStateChanged += OnChildCheckStateChanged;
        _children.Add(child);
    }

    private void OnChildCheckStateChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(IsChecked));
        CheckStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnEntryPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(StatusEntryViewModel.IsSelected))
        {
            return;
        }

        OnPropertyChanged(nameof(IsChecked));
        CheckStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void SortChildren()
    {
        if (_children.Count == 0)
        {
            return;
        }

        var ordered = _children
            .OrderByDescending(child => child.IsDirectory)
            .ThenBy(child => child.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        _children.Clear();
        foreach (var child in ordered)
        {
            _children.Add(child);
            child.SortChildren();
        }
    }

    /// <summary>
    /// 把只有单个子目录的目录链压缩为一个节点，例如
    /// src → main → java → com 显示为 src\main\java\com，避免深层目录占用大量空行。
    /// </summary>
    private void CompactDirectoryChains()
    {
        if (_entry is not null)
        {
            return;
        }

        foreach (var child in _children)
        {
            child.CompactDirectoryChains();
        }

        while (_children.Count == 1 && _children[0].IsDirectory)
        {
            var single = _children[0];
            single.CheckStateChanged -= OnChildCheckStateChanged;
            _children.Clear();

            Name = Path.Combine(Name, single.Name);
            RelativePath = single.RelativePath;

            foreach (var grandchild in single._children.ToList())
            {
                grandchild.CheckStateChanged -= single.OnChildCheckStateChanged;
                AddChild(grandchild);
            }

            single._children.Clear();
        }
    }
}
