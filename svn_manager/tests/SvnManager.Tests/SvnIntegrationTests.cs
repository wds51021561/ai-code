using System.Diagnostics;
using System.IO;
using SvnManager.App.Models;
using SvnManager.App.Services;

namespace SvnManager.Tests;

public sealed class SvnIntegrationTests : IDisposable
{
    private readonly string _root;
    private readonly string _workingCopyPath;
    private readonly RepoConfig? _repository;
    private readonly SvnRepositoryService? _service;
    private readonly string? _svnExe;
    private readonly string _repositoryUrl;

    public SvnIntegrationTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "svnmanager-it-" + Guid.NewGuid().ToString("N"));
        _workingCopyPath = Path.Combine(_root, "wc");
        _repositoryUrl = string.Empty;

        var svnExe = ToolLocator.FindSvn(null);
        _svnExe = svnExe;
        var svnAdminExe = Path.Combine(Path.GetDirectoryName(svnExe) ?? string.Empty, "svnadmin.exe");
        if (!File.Exists(svnExe) || !File.Exists(svnAdminExe))
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(_root);
            var repositoryPath = Path.Combine(_root, "repo");
            Run(svnAdminExe, ["create", repositoryPath]);
            var repositoryUrl = new Uri(repositoryPath).AbsoluteUri;
            _repositoryUrl = repositoryUrl;
            Run(svnExe, ["checkout", repositoryUrl, _workingCopyPath]);

            var paths = new AppPaths(Path.Combine(_root, "appdata"));
            var cli = new SvnCli
            {
                ExecutablePath = svnExe,
                DefaultTimeout = TimeSpan.FromMinutes(2),
            };

            _service = new SvnRepositoryService(cli, new SvnXmlParser(), new CredentialStore(paths), paths);
            _repository = new RepoConfig
            {
                Id = "integration",
                Name = "integration",
                WorkingCopyPath = _workingCopyPath,
                Url = repositoryUrl,
            };
        }
        catch (Exception)
        {
            _service = null;
            _repository = null;
        }
    }

    [Fact]
    public async Task Add_Commit_Log_Status_RoundTrip_WithChineseFileName()
    {
        if (_service is null || _repository is null)
        {
            return;
        }

        var file = Path.Combine(_workingCopyPath, "需求说明.txt");
        await File.WriteAllTextAsync(file, "第一版");

        await _service.AddAsync(_repository, [file]);
        var statuses = await _service.GetStatusAsync(_repository, checkRemote: false);

        Assert.Contains(statuses, entry =>
            entry.ItemStatus == SvnStatusKind.Added && entry.RelativePath == "需求说明.txt");

        var commit = await _service.CommitAsync(_repository, [file], "初始化文件");
        Assert.True(commit.Success);

        var logs = await _service.GetLogAsync(_repository, 10);
        var log = Assert.Single(logs);
        Assert.Equal(1, log.Revision);
        Assert.Equal("初始化文件", log.Message);

        await File.WriteAllTextAsync(file, "第二版");
        statuses = await _service.GetStatusAsync(_repository, checkRemote: false);
        Assert.Contains(statuses, entry => entry.ItemStatus == SvnStatusKind.Modified);

        var info = await _service.GetInfoAsync(_workingCopyPath, _repository.Id);
        Assert.Contains("repo", info.Url);

        // 根目录 BASE 仍为 r0，svnversion 应返回工作副本实际版本 r1
        var workingCopyRevision = await _service.GetWorkingCopyRevisionAsync(_repository);
        Assert.Equal(1, workingCopyRevision);
    }

    [Fact]
    public async Task Add_ManyChineseFiles_UsesTargetsFileAndSucceeds()
    {
        if (_service is null || _repository is null)
        {
            return;
        }

        var files = Enumerable.Range(1, 45)
            .Select(index => Path.Combine(_workingCopyPath, $"文件{index}.txt"))
            .ToList();

        foreach (var file in files)
        {
            await File.WriteAllTextAsync(file, "内容");
        }

        await _service.AddAsync(_repository, files);
        var statuses = await _service.GetStatusAsync(_repository, checkRemote: false);

        Assert.Equal(45, statuses.Count(entry => entry.ItemStatus == SvnStatusKind.Added));

        var commit = await _service.CommitAsync(_repository, files, "批量添加中文文件");
        Assert.True(commit.Success);
    }

    [Fact]
    public async Task Add_FileInsideUnversionedDirectory_AddsParentDirectories()
    {
        if (_service is null || _repository is null)
        {
            return;
        }

        var directory = Path.Combine(_workingCopyPath, "新目录", "子目录");
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, "a.txt");
        await File.WriteAllTextAsync(file, "a");

        await _service.AddAsync(_repository, [file]);
        var statuses = await _service.GetStatusAsync(_repository, checkRemote: false);

        Assert.Contains(statuses, entry =>
            entry.ItemStatus == SvnStatusKind.Added
            && entry.RelativePath == Path.Combine("新目录", "子目录", "a.txt"));
        Assert.Contains(statuses, entry =>
            entry.ItemStatus == SvnStatusKind.Added
            && entry.RelativePath == Path.Combine("新目录", "子目录"));
        Assert.Contains(statuses, entry =>
            entry.ItemStatus == SvnStatusKind.Added
            && entry.RelativePath == "新目录");

        var commitTargets = CommitTargetResolver.IncludeAddedParentDirectories(
            [file],
            statuses.Where(entry => Directory.Exists(entry.Path)).Select(entry => entry.Path),
            _workingCopyPath);
        Assert.Equal(3, commitTargets.Count);

        var commit = await _service.CommitAsync(_repository, commitTargets, "新增嵌套目录文件");
        Assert.True(commit.Success);
    }

    [Fact]
    public async Task Update_WithConflictingLocalChange_ReportsConflictAndCreatesConflictCopies()
    {
        if (_service is null || _repository is null || _svnExe is null || string.IsNullOrEmpty(_repositoryUrl))
        {
            return;
        }

        var file = Path.Combine(_workingCopyPath, "conflict.txt");
        await File.WriteAllTextAsync(file, "base");
        await _service.AddAsync(_repository, [file]);
        await _service.CommitAsync(_repository, [file], "base version");

        var secondWorkingCopy = Path.Combine(_root, "wc2");
        Run(_svnExe, ["checkout", _repositoryUrl, secondWorkingCopy]);

        await File.WriteAllTextAsync(file, "mine");
        await _service.CommitAsync(_repository, [file], "change from wc1");

        var secondFile = Path.Combine(secondWorkingCopy, "conflict.txt");
        await File.WriteAllTextAsync(secondFile, "theirs");
        RunIgnoreExitCode(_svnExe, ["update", "--accept", "postpone", secondWorkingCopy]);

        var secondRepository = new RepoConfig
        {
            Id = "integration-2",
            Name = "integration-2",
            WorkingCopyPath = secondWorkingCopy,
            Url = _repositoryUrl,
        };

        var statuses = await _service.GetStatusAsync(secondRepository, checkRemote: false);

        Assert.Contains(statuses, entry => entry.ItemStatus == SvnStatusKind.Conflicted);
        Assert.True(
            File.Exists(secondFile + ".mine") || File.Exists(secondFile + ".r1"),
            "更新冲突后应生成 .mine 或 .rXXX 冲突副本");
    }

    [Fact]
    public async Task GetStatus_OnCleanWorkingCopy_ReturnsEmpty()
    {
        if (_service is null || _repository is null)
        {
            return;
        }

        var statuses = await _service.GetStatusAsync(_repository, checkRemote: false);

        Assert.Empty(statuses);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }

                Directory.Delete(_root, recursive: true);
            }
        }
        catch (Exception)
        {
            // 临时目录清理失败不影响测试结果
        }
    }

    private static void Run(string executable, string[] arguments)
    {
        var (exitCode, output, error) = Execute(executable, arguments);
        if (exitCode != 0)
        {
            throw new InvalidOperationException($"{executable} 失败：{error}{output}");
        }
    }

    private static void RunIgnoreExitCode(string executable, string[] arguments) =>
        Execute(executable, arguments);

    private static (int ExitCode, string Output, string Error) Execute(string executable, string[] arguments)
    {
        var startInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"无法启动 {executable}");

        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit(60_000);

        return (process.ExitCode, output, error);
    }
}
