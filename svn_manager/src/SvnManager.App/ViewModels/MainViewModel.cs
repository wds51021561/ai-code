using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SvnManager.App.Models;
using SvnManager.App.Services;

namespace SvnManager.App.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private const int MaxOutputLines = 4000;

    private static readonly string[] DefaultIgnorePatterns =
    [
        ".git",
        ".idea",
        ".vscode",
        "bin",
        "obj",
        "node_modules",
        "dist",
        "*.log",
    ];

    private readonly RepoStore _repoStore;
    private readonly SettingsStore _settingsStore;
    private readonly CredentialStore _credentialStore;
    private readonly SvnRepositoryService _svn;
    private readonly TortoiseIntegration _tortoise;
    private readonly AppPaths _paths;
    private readonly IDialogService _dialogs;

    private readonly Queue<string> _outputLines = new();
    private readonly DispatcherTimer _autoRefreshTimer;
    private CancellationTokenSource? _currentCts;
    private DateTime _lastOutputFlush = DateTime.MinValue;

    public MainViewModel(
        RepoStore repoStore,
        SettingsStore settingsStore,
        CredentialStore credentialStore,
        SvnRepositoryService svn,
        TortoiseIntegration tortoise,
        AppPaths paths,
        IDialogService dialogs)
    {
        _repoStore = repoStore;
        _settingsStore = settingsStore;
        _credentialStore = credentialStore;
        _svn = svn;
        _tortoise = tortoise;
        _paths = paths;
        _dialogs = dialogs;

        _settings = settingsStore.Load();
        ApplySettings();
        LoadCommitHistory();

        foreach (var config in _repoStore.Load())
        {
            Repositories.Add(new RepoViewModel(config));
        }

        _autoRefreshTimer = new DispatcherTimer();
        _autoRefreshTimer.Tick += OnAutoRefreshTick;
        ConfigureAutoRefresh();

        CheckRemote = _settings.ShowRemoteStatusByDefault;

        AppendOutput($"SvnManager 已启动，svn 可执行文件：{_svn.Cli.ExecutablePath}");

        if (Repositories.Count > 0)
        {
            SelectedRepository = Repositories[0];
        }
    }

    public ObservableCollection<RepoViewModel> Repositories { get; } = [];

    public ObservableCollection<StatusEntryViewModel> StatusEntries { get; } = [];

    public ObservableCollection<LogItemViewModel> LogEntries { get; } = [];

    public ObservableCollection<string> CommitHistory { get; } = [];

    [ObservableProperty]
    private AppSettings _settings;

    [ObservableProperty]
    private RepoViewModel? _selectedRepository;

    [ObservableProperty]
    private StatusEntryViewModel? _selectedStatusEntry;

    [ObservableProperty]
    private LogItemViewModel? _selectedLogEntry;

    [ObservableProperty]
    private string _commitMessage = string.Empty;

    [ObservableProperty]
    private string _outputText = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _statusMessage = "就绪";

    [ObservableProperty]
    private bool _checkRemote;

    [ObservableProperty]
    private int _selectedTabIndex;

    public string SelectedRepositoryTitle =>
        SelectedRepository is null ? "未选择仓库" : $"{SelectedRepository.Name}  ·  {SelectedRepository.WorkingCopyPath}";

    public string SelectedConflictHint
    {
        get
        {
            var count = StatusEntries.Count(entry => entry.IsConflicted);
            return count == 0 ? "当前仓库没有冲突文件。" : $"当前仓库有 {count} 个冲突文件，请在列表中选中后处理。";
        }
    }

    public IReadOnlyList<SvnChangedPath> SelectedLogPaths =>
        SelectedLogEntry?.ChangedPaths ?? [];

    partial void OnSelectedRepositoryChanged(RepoViewModel? value)
    {
        SelectedStatusEntry = null;
        SelectedLogEntry = null;
        StatusEntries.Clear();
        LogEntries.Clear();
        OnPropertyChanged(nameof(SelectedRepositoryTitle));
        OnPropertyChanged(nameof(SelectedConflictHint));

        if (value is null)
        {
            return;
        }

        CommitMessage = Settings.CommitMessageTemplate;
        _ = RefreshSelectedAsync();
    }

    partial void OnSelectedLogEntryChanged(LogItemViewModel? value) =>
        OnPropertyChanged(nameof(SelectedLogPaths));

    partial void OnCheckRemoteChanged(bool value) => _ = RefreshSelectedAsync();

    partial void OnSettingsChanged(AppSettings value) => OnPropertyChanged(nameof(SelectedRepositoryTitle));

    [RelayCommand]
    private async Task AddRepositoryAsync()
    {
        var request = _dialogs.ShowAddRepository();
        if (request is null)
        {
            return;
        }

        if (!Directory.Exists(request.WorkingCopyPath))
        {
            _dialogs.ShowError("添加仓库失败", $"目录不存在：{request.WorkingCopyPath}");
            return;
        }

        var config = new RepoConfig
        {
            Name = request.Name,
            WorkingCopyPath = request.WorkingCopyPath,
            Username = request.Username,
        };

        await RunAsync(null, "添加仓库", async token =>
        {
            SvnInfo info;
            try
            {
                info = await _svn.GetInfoAsync(config.WorkingCopyPath, config.Id, AppendOutput, token);
            }
            catch (SvnAuthRequiredException)
            {
                var credentials = _dialogs.ShowCredentials(config.Name, request.Username);
                if (credentials is null)
                {
                    throw;
                }

                _credentialStore.Save(config.Id, credentials);
                config.Username = credentials.Username;
                info = await _svn.GetInfoAsync(config.WorkingCopyPath, config.Id, AppendOutput, token);
            }

            if (!string.Equals(info.Kind, "dir", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("所选目录不是 SVN 工作副本的根目录。");
            }

            config.Url = info.Url;
            var repository = new RepoViewModel(config) { Revision = info.Revision };
            Repositories.Add(repository);
            PersistRepositories();
            SelectedRepository = repository;
            AppendOutput($"已添加仓库 {config.Name}（r{info.Revision}）：{config.Url}");
        });
    }

    [RelayCommand]
    private void RemoveRepository()
    {
        var repository = SelectedRepository;
        if (repository is null)
        {
            return;
        }

        if (!_dialogs.Confirm("移除仓库", $"仅从工具中移除“{repository.Name}”的配置，不会删除本地文件。是否继续？"))
        {
            return;
        }

        Repositories.Remove(repository);
        _credentialStore.Remove(repository.Id);
        PersistRepositories();
        SelectedRepository = Repositories.FirstOrDefault();
        AppendOutput($"已移除仓库配置：{repository.Name}");
    }

    [RelayCommand]
    private Task RefreshAsync() => RefreshSelectedAsync();

    [RelayCommand]
    private async Task RefreshAllAsync()
    {
        var repositories = Repositories.ToList();
        if (repositories.Count == 0 || IsBusy)
        {
            return;
        }

        await RunAsync(null, "刷新全部仓库", async token =>
        {
            using var gate = new SemaphoreSlim(2);
            await Task.WhenAll(repositories.Select(async repository =>
            {
                await gate.WaitAsync(token);
                try
                {
                    await RefreshStatusAsync(repository, checkRemote: false, updateStatusList: false, token);
                }
                finally
                {
                    gate.Release();
                }
            }));
            await RefreshStatusAsync(
                SelectedRepository ?? repositories[0],
                CheckRemote,
                updateStatusList: true,
                token);
        });
    }

    private Task RefreshSelectedAsync()
    {
        var repository = SelectedRepository;
        if (repository is null)
        {
            return Task.CompletedTask;
        }

        return RunAsync(repository, "刷新状态", token =>
            RefreshStatusAsync(repository, CheckRemote, updateStatusList: true, token));
    }

    [RelayCommand]
    private async Task UpdateAsync()
    {
        var repository = SelectedRepository;
        if (repository is null)
        {
            return;
        }

        await RunAsync(repository, "更新", async token =>
        {
            AppendOutput($"正在更新 {repository.Name}……");
            var result = await _svn.UpdateAsync(repository.Config, AppendOutput, token);
            AppendOutput(result.StandardOutput);
            await RefreshStatusAsync(repository, CheckRemote, updateStatusList: true, token);

            if (StatusEntries.Any(entry => entry.IsConflicted))
            {
                _dialogs.ShowInfo("更新完成", "更新完成，但工作副本存在冲突文件，请到“冲突”页处理。");
            }
        });
    }

    [RelayCommand]
    private async Task CleanupAsync()
    {
        var repository = SelectedRepository;
        if (repository is null)
        {
            return;
        }

        await RunAsync(repository, "清理", async token =>
        {
            AppendOutput($"正在清理 {repository.Name}……");
            var result = await _svn.CleanupAsync(repository.Config, log: AppendOutput, cancellationToken: token);
            AppendOutput(result.StandardOutput);
            AppendOutput("清理完成。");
            await RefreshStatusAsync(repository, false, updateStatusList: true, token);
        });
    }

    [RelayCommand]
    private async Task RevertSelectedAsync()
    {
        var repository = SelectedRepository;
        if (repository is null)
        {
            return;
        }

        var targets = StatusEntries
            .Where(entry => entry.IsSelected && !entry.IsUnversioned)
            .Select(entry => entry.FullPath)
            .ToList();

        if (targets.Count == 0)
        {
            _dialogs.ShowInfo("还原", "请先勾选要还原的已纳入版本控制的文件。");
            return;
        }

        if (!_dialogs.Confirm("还原确认", $"将丢弃 {targets.Count} 个文件的本地修改，且不可恢复。是否继续？"))
        {
            return;
        }

        await RunAsync(repository, "还原", async token =>
        {
            var result = await _svn.RevertAsync(repository.Config, targets, AppendOutput, token);
            AppendOutput(result.StandardOutput);
            await RefreshStatusAsync(repository, false, updateStatusList: true, token);
        });
    }

    [RelayCommand]
    private async Task CommitAsync()
    {
        var repository = SelectedRepository;
        if (repository is null)
        {
            return;
        }

        var targets = StatusEntries
            .Where(entry => entry.IsSelected && entry.CanCommit)
            .Select(entry => entry.FullPath)
            .ToList();

        if (targets.Count == 0)
        {
            _dialogs.ShowInfo("提交", "请先勾选要提交的文件。");
            return;
        }

        var message = CommitMessage.Trim();
        if (message.Length == 0)
        {
            _dialogs.ShowError("提交", "请填写提交说明。");
            return;
        }

        if (!_dialogs.Confirm("提交确认", $"仓库：{repository.Name}\n文件数：{targets.Count}\n\n提交说明：\n{message}"))
        {
            return;
        }

        await RunAsync(repository, "提交", async token =>
        {
            var result = await _svn.CommitAsync(repository.Config, targets, message, AppendOutput, token);
            AppendOutput(result.StandardOutput);
            AddCommitHistory(message);
            CommitMessage = string.Empty;
            await RefreshStatusAsync(repository, false, updateStatusList: true, token);
            StatusMessage = $"提交完成：{repository.Name}";
        });
    }

    [RelayCommand]
    private async Task LoadLogAsync()
    {
        var repository = SelectedRepository;
        if (repository is null)
        {
            return;
        }

        await RunAsync(repository, "读取提交日志", async token =>
        {
            var logs = await _svn.GetLogAsync(
                repository.Config,
                Settings.LogEntryLimit,
                log: AppendOutput,
                cancellationToken: token);

            LogEntries.Clear();
            foreach (var log in logs)
            {
                LogEntries.Add(new LogItemViewModel(log));
            }

            SelectedLogEntry = LogEntries.FirstOrDefault();
            AppendOutput($"已加载 {LogEntries.Count} 条提交日志。");
        });
    }

    [RelayCommand]
    private async Task AddToVersionControlAsync()
    {
        var repository = SelectedRepository;
        if (repository is null)
        {
            return;
        }

        var targets = StatusEntries
            .Where(entry => entry.IsSelected && entry.IsUnversioned)
            .Select(entry => entry.FullPath)
            .ToList();

        if (targets.Count == 0)
        {
            _dialogs.ShowInfo("纳入版本控制", "请先勾选“未纳入”状态的文件。");
            return;
        }

        await RunAsync(repository, "纳入版本控制", async token =>
        {
            var result = await _svn.AddAsync(repository.Config, targets, AppendOutput, token);
            AppendOutput(result.StandardOutput);
            await RefreshStatusAsync(repository, false, updateStatusList: true, token);
        });
    }

    [RelayCommand]
    private async Task DeleteSelectedAsync()
    {
        var repository = SelectedRepository;
        if (repository is null)
        {
            return;
        }

        var selected = StatusEntries.Where(entry => entry.IsSelected).ToList();
        if (selected.Count == 0)
        {
            _dialogs.ShowInfo("删除", "请先勾选要删除的文件。");
            return;
        }

        if (!_dialogs.Confirm("删除确认", $"将删除 {selected.Count} 个文件（已纳入版本控制的会标记为删除，未纳入的直接删除文件）。是否继续？"))
        {
            return;
        }

        await RunAsync(repository, "删除", async token =>
        {
            var versioned = selected.Where(entry => !entry.IsUnversioned).Select(entry => entry.FullPath).ToList();
            var unversioned = selected.Where(entry => entry.IsUnversioned).ToList();

            if (versioned.Count > 0)
            {
                var result = await _svn.DeleteAsync(repository.Config, versioned, AppendOutput, token);
                AppendOutput(result.StandardOutput);
            }

            foreach (var entry in unversioned)
            {
                try
                {
                    if (File.Exists(entry.FullPath))
                    {
                        File.Delete(entry.FullPath);
                    }
                    else if (Directory.Exists(entry.FullPath))
                    {
                        Directory.Delete(entry.FullPath, recursive: true);
                    }
                }
                catch (Exception ex)
                {
                    AppendOutput($"删除失败 {entry.RelativePath}：{ex.Message}");
                }
            }

            await RefreshStatusAsync(repository, false, updateStatusList: true, token);
        });
    }

    [RelayCommand]
    private async Task ResolveSelectedAsync()
    {
        var repository = SelectedRepository;
        var entry = SelectedStatusEntry;
        if (repository is null || entry is null || !entry.IsConflicted)
        {
            _dialogs.ShowInfo("标记已解决", "请先在列表中选中一个冲突文件。");
            return;
        }

        if (!_dialogs.Confirm("标记已解决", $"确认已手工处理完冲突并标记为已解决？\n\n{entry.RelativePath}"))
        {
            return;
        }

        await RunAsync(repository, "标记冲突已解决", async token =>
        {
            var result = await _svn.ResolveAsync(
                repository.Config,
                entry.Model,
                SvnCommandBuilder.AcceptWorking,
                AppendOutput,
                token);
            AppendOutput(result.StandardOutput);
            await RefreshStatusAsync(repository, false, updateStatusList: true, token);
        });
    }

    [RelayCommand]
    private async Task OpenConflictMergeAsync()
    {
        var repository = SelectedRepository;
        var entry = SelectedStatusEntry;
        if (repository is null || entry is null || !entry.IsConflicted)
        {
            _dialogs.ShowInfo("解决冲突", "请先在列表中选中一个冲突文件。");
            return;
        }

        await RunAsync(repository, "启动冲突合并工具", async token =>
        {
            var opened = await _tortoise.OpenConflictMergeAsync(
                repository.Config,
                entry.Model,
                Settings.TortoiseMergePath,
                AppendOutput,
                token);

            if (opened)
            {
                _dialogs.ShowInfo(
                    "解决冲突",
                    "已打开 TortoiseMerge。保存合并结果后，回到本工具点击“标记已解决”。");
            }
        });
    }

    [RelayCommand]
    private void OpenRevisionDiff()
    {
        var repository = SelectedRepository;
        var log = SelectedLogEntry;
        if (repository is null || log is null)
        {
            return;
        }

        _tortoise.OpenDiff(
            repository.WorkingCopyPath,
            log.Revision > 1 ? log.Revision - 1 : null,
            log.Revision,
            AppendOutput);
    }

    [RelayCommand]
    private void OpenFileDiff()
    {
        var entry = SelectedStatusEntry;
        if (entry is null || entry.IsUnversioned)
        {
            return;
        }

        _tortoise.OpenDiff(entry.FullPath, null, null, AppendOutput);
    }

    [RelayCommand]
    private void OpenFolder()
    {
        var repository = SelectedRepository;
        if (repository is not null)
        {
            _tortoise.OpenInExplorer(repository.WorkingCopyPath);
        }
    }

    [RelayCommand]
    private void OpenSelectedInExplorer()
    {
        var entry = SelectedStatusEntry;
        if (entry is not null)
        {
            _tortoise.OpenInExplorer(entry.FullPath);
        }
    }

    [RelayCommand]
    private void SelectAll()
    {
        foreach (var entry in StatusEntries.Where(entry => entry.CanCommit || entry.IsUnversioned))
        {
            entry.IsSelected = true;
        }
    }

    [RelayCommand]
    private void ClearSelection()
    {
        foreach (var entry in StatusEntries)
        {
            entry.IsSelected = false;
        }
    }

    [RelayCommand]
    private async Task InitializeIgnoreAsync()
    {
        var repository = SelectedRepository;
        if (repository is null)
        {
            return;
        }

        if (!_dialogs.Confirm(
                "初始化忽略规则",
                "将在工作副本根目录设置 svn:ignore，避免 .git/.idea/bin/obj 等目录被 SVN 误纳入。\n\n是否继续？"))
        {
            return;
        }

        await RunAsync(repository, "设置 svn:ignore", async token =>
        {
            await _svn.SetIgnoreAsync(repository.Config, DefaultIgnorePatterns, AppendOutput, token);
            var current = await _svn.GetIgnoreAsync(repository.Config, AppendOutput, token);
            AppendOutput("当前 svn:ignore：" + Environment.NewLine + current);
            await RefreshStatusAsync(repository, false, updateStatusList: true, token);
        });
    }

    [RelayCommand]
    private void OpenSettings()
    {
        var updated = _dialogs.ShowSettings(Settings);
        if (updated is null)
        {
            return;
        }

        Settings = updated;
        _settingsStore.Save(updated);
        ApplySettings();
        ConfigureAutoRefresh();
        AppendOutput("设置已保存。");
    }

    [RelayCommand]
    private void CancelOperation() => _currentCts?.Cancel();

    [RelayCommand]
    private void ClearOutput()
    {
        _outputLines.Clear();
        OutputText = string.Empty;
    }

    private async Task RefreshStatusAsync(
        RepoViewModel repository,
        bool checkRemote,
        bool updateStatusList,
        CancellationToken token)
    {
        repository.IsBusy = true;
        try
        {
            var statuses = await _svn.GetStatusAsync(repository.Config, checkRemote, AppendOutput, token);

            long revision = repository.Revision;
            try
            {
                revision = await _svn.GetWorkingCopyRevisionAsync(repository.Config, null, token);
            }
            catch (SvnAuthRequiredException)
            {
                // 状态已获取成功时忽略版本查询的认证失败
            }
            catch (SvnCommandException)
            {
                // 保留旧 revision
            }

            repository.Revision = revision;
            repository.PendingCount = statuses.Count(entry => entry.CanCommit);
            repository.ConflictCount = statuses.Count(entry => entry.IsConflicted);
            repository.StatusMessage = $"r{revision} · {repository.Summary}";

            if (!updateStatusList)
            {
                return;
            }

            var previousSelection = StatusEntries
                .Where(entry => entry.IsSelected)
                .Select(entry => entry.FullPath)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            SelectedStatusEntry = null;
            StatusEntries.Clear();
            foreach (var status in statuses)
            {
                StatusEntries.Add(new StatusEntryViewModel(status)
                {
                    IsSelected = previousSelection.Contains(status.Path),
                });
            }

            OnPropertyChanged(nameof(SelectedConflictHint));
            StatusMessage = $"{repository.Name} 已刷新：{statuses.Count} 项变更";
        }
        finally
        {
            repository.IsBusy = false;
        }
    }

    private async Task RunAsync(
        RepoViewModel? repository,
        string activity,
        Func<CancellationToken, Task> action,
        bool allowCredentialRetry = true)
    {
        if (IsBusy)
        {
            AppendOutput("当前有操作正在进行，请稍候或先点击“取消”。");
            return;
        }

        IsBusy = true;
        StatusMessage = activity + "……";
        _currentCts?.Dispose();
        _currentCts = new CancellationTokenSource();
        var token = _currentCts.Token;

        try
        {
            await action(token);
            StatusMessage = "完成：" + activity;
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "已取消";
            AppendOutput("操作已取消。");
        }
        catch (SvnAuthRequiredException ex)
        {
            AppendOutput(ex.Message);
            if (allowCredentialRetry && repository is not null && TrySaveCredentials(repository))
            {
                try
                {
                    await action(token);
                    StatusMessage = "完成：" + activity;
                }
                catch (Exception retryException)
                {
                    ReportError(activity, retryException);
                }
            }
            else
            {
                AppendOutput("未提供有效凭据，操作中止。");
            }
        }
        catch (WorkingCopyLockedException ex)
        {
            AppendOutput(ex.Message);
            _dialogs.ShowError("工作副本被锁定", ex.Message);
        }
        catch (Exception ex)
        {
            ReportError(activity, ex);
        }
        finally
        {
            IsBusy = false;
            FlushOutput();
            _currentCts?.Dispose();
            _currentCts = null;
        }
    }

    private bool TrySaveCredentials(RepoViewModel repository)
    {
        var credentials = _dialogs.ShowCredentials(repository.Name, repository.Config.Username);
        if (credentials is null)
        {
            return false;
        }

        _credentialStore.Save(repository.Id, credentials);
        repository.Config.Username = credentials.Username;
        PersistRepositories();
        AppendOutput($"已保存 {repository.Name} 的登录凭据（DPAPI 加密）。");
        return true;
    }

    private void ReportError(string activity, Exception exception)
    {
        var message = exception is SvnCommandException svnException && !string.IsNullOrWhiteSpace(svnException.Result.StandardError)
            ? svnException.Result.StandardError.Trim()
            : exception.Message;

        AppendOutput($"[失败] {activity}：{message}");
        FlushOutput();
        StatusMessage = "失败：" + activity;
        _dialogs.ShowError(activity + " 失败", message);
    }

    private void ApplySettings()
    {
        _svn.Cli.ExecutablePath = ToolLocator.FindSvn(Settings.SvnExePath);
        _svn.Cli.DefaultTimeout = TimeSpan.FromMinutes(Math.Clamp(Settings.TimeoutMinutes, 1, 120));
    }

    private void ConfigureAutoRefresh()
    {
        _autoRefreshTimer.Stop();
        var seconds = Settings.AutoRefreshSeconds;
        if (seconds < 10)
        {
            return;
        }

        _autoRefreshTimer.Interval = TimeSpan.FromSeconds(seconds);
        _autoRefreshTimer.Start();
    }

    private async void OnAutoRefreshTick(object? sender, EventArgs e)
    {
        if (IsBusy)
        {
            return;
        }

        await RefreshAllAsync();
    }

    private void PersistRepositories() =>
        _repoStore.Save(Repositories.Select(repository => repository.Config));

    private void LoadCommitHistory()
    {
        var history = JsonFileStore.Load(_paths.CommitHistoryFile, () => new List<string>());
        foreach (var item in history)
        {
            CommitHistory.Add(item);
        }
    }

    private void AddCommitHistory(string message)
    {
        var firstLine = message.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
        if (string.IsNullOrWhiteSpace(firstLine))
        {
            return;
        }

        var existing = CommitHistory.FirstOrDefault(item =>
            string.Equals(item, firstLine, StringComparison.Ordinal));
        if (existing is not null)
        {
            CommitHistory.Remove(existing);
        }

        CommitHistory.Insert(0, firstLine);
        while (CommitHistory.Count > 20)
        {
            CommitHistory.RemoveAt(CommitHistory.Count - 1);
        }

        JsonFileStore.Save(_paths.CommitHistoryFile, CommitHistory.ToList());
    }

    private void AppendOutput(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return;
        }

        foreach (var single in line.Split('\n'))
        {
            var text = single.TrimEnd('\r');
            if (text.Length > 0)
            {
                _outputLines.Enqueue(text);
            }
        }

        while (_outputLines.Count > MaxOutputLines)
        {
            _outputLines.Dequeue();
        }

        if ((DateTime.UtcNow - _lastOutputFlush).TotalMilliseconds < 150)
        {
            return;
        }

        FlushOutput();
    }

    private void FlushOutput()
    {
        _lastOutputFlush = DateTime.UtcNow;
        OutputText = string.Join(Environment.NewLine, _outputLines);
    }
}
