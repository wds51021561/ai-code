using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using SvnManager.App.Models;

namespace SvnManager.App.Services;

public sealed class SvnRepositoryService
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private const int InlineTargetLimit = 40;

    private const int InlineTargetLengthLimit = 6000;

    private readonly SvnCli _cli;
    private readonly SvnXmlParser _parser;
    private readonly CredentialStore _credentials;
    private readonly AppPaths _paths;

    public SvnRepositoryService(SvnCli cli, SvnXmlParser parser, CredentialStore credentials, AppPaths paths)
    {
        _cli = cli;
        _parser = parser;
        _credentials = credentials;
        _paths = paths;
    }

    public SvnCli Cli => _cli;

    public async Task<SvnInfo> GetInfoAsync(
        string path,
        string? repositoryId,
        Action<string>? log = null,
        CancellationToken cancellationToken = default)
    {
        var result = await ExecuteAsync(
            repositoryId,
            SvnCommandBuilder.Info(path),
            path,
            log,
            cancellationToken).ConfigureAwait(false);

        return _parser.ParseInfo(result.StandardOutput, path);
    }

    public async Task<IReadOnlyList<SvnStatusEntry>> GetStatusAsync(
        RepoConfig repository,
        bool checkRemote,
        Action<string>? log = null,
        CancellationToken cancellationToken = default)
    {
        var result = await ExecuteAsync(
            repository.Id,
            SvnCommandBuilder.Status(repository.WorkingCopyPath, checkRemote),
            repository.WorkingCopyPath,
            log,
            cancellationToken).ConfigureAwait(false);

        return _parser.ParseStatus(result.StandardOutput, repository.WorkingCopyPath);
    }

    public Task<SvnCommandResult> UpdateAsync(
        RepoConfig repository,
        Action<string>? log = null,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            repository.Id,
            SvnCommandBuilder.Update(repository.WorkingCopyPath),
            repository.WorkingCopyPath,
            log,
            cancellationToken);

    public Task<SvnCommandResult> CleanupAsync(
        RepoConfig repository,
        bool removeUnversioned = false,
        bool removeIgnored = false,
        Action<string>? log = null,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            repository.Id,
            SvnCommandBuilder.Cleanup(repository.WorkingCopyPath, removeUnversioned, removeIgnored),
            repository.WorkingCopyPath,
            log,
            cancellationToken);

    public async Task<SvnCommandResult> CommitAsync(
        RepoConfig repository,
        IReadOnlyCollection<string> targets,
        string message,
        Action<string>? log = null,
        CancellationToken cancellationToken = default)
    {
        if (targets.Count == 0)
        {
            throw new InvalidOperationException("请至少选择一个要提交的文件。");
        }

        var messageFile = Path.Combine(_paths.TempDirectory, $"message-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(messageFile, message, Utf8NoBom, cancellationToken).ConfigureAwait(false);

        try
        {
            return await ExecuteTargetsAsync(
                repository,
                inline => SvnCommandBuilder.Commit(inline, messageFile),
                targetsFile => SvnCommandBuilder.Commit(targetsFile, messageFile),
                targets,
                log,
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            TryDelete(messageFile);
        }
    }

    public Task<SvnCommandResult> RevertAsync(
        RepoConfig repository,
        IReadOnlyCollection<string> targets,
        Action<string>? log = null,
        CancellationToken cancellationToken = default) =>
        ExecuteTargetsAsync(
            repository,
            SvnCommandBuilder.Revert,
            SvnCommandBuilder.Revert,
            targets,
            log,
            cancellationToken);

    public Task<SvnCommandResult> AddAsync(
        RepoConfig repository,
        IReadOnlyCollection<string> targets,
        Action<string>? log = null,
        CancellationToken cancellationToken = default) =>
        ExecuteTargetsAsync(
            repository,
            SvnCommandBuilder.Add,
            SvnCommandBuilder.Add,
            targets,
            log,
            cancellationToken);

    public Task<SvnCommandResult> DeleteAsync(
        RepoConfig repository,
        IReadOnlyCollection<string> targets,
        Action<string>? log = null,
        CancellationToken cancellationToken = default) =>
        ExecuteTargetsAsync(
            repository,
            SvnCommandBuilder.Delete,
            SvnCommandBuilder.Delete,
            targets,
            log,
            cancellationToken);

    public Task<SvnCommandResult> ResolveAsync(
        RepoConfig repository,
        SvnStatusEntry entry,
        string accept = SvnCommandBuilder.AcceptWorking,
        Action<string>? log = null,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            repository.Id,
            SvnCommandBuilder.Resolve(entry.Path, accept),
            repository.WorkingCopyPath,
            log,
            cancellationToken);

    public async Task<IReadOnlyList<SvnLogEntry>> GetLogAsync(
        RepoConfig repository,
        int limit,
        long? startRevision = null,
        long? endRevision = null,
        Action<string>? log = null,
        CancellationToken cancellationToken = default)
    {
        var result = await ExecuteAsync(
            repository.Id,
            SvnCommandBuilder.Log(repository.WorkingCopyPath, limit, startRevision, endRevision),
            repository.WorkingCopyPath,
            log,
            cancellationToken).ConfigureAwait(false);

        return _parser.ParseLog(result.StandardOutput);
    }

    /// <summary>
    /// 读取仓库中指定版本的原始文件内容（不经过文本编码转换）。
    /// </summary>
    public async Task<byte[]> CatAsync(
        RepoConfig repository,
        string path,
        string revision,
        Action<string>? log = null,
        CancellationToken cancellationToken = default)
    {
        log?.Invoke($"svn cat -r {revision} {path}");
        try
        {
            return await _cli.RunRawAsync(
                SvnCommandBuilder.Cat(path, revision),
                repository.WorkingCopyPath,
                cancellationToken).ConfigureAwait(false);
        }
        catch (SvnAuthRequiredException)
        {
            var credentials = _credentials.Get(repository.Id);
            if (credentials is null)
            {
                throw;
            }

            var arguments = SvnCommandBuilder.Cat(path, revision);
            arguments.Add("--username");
            arguments.Add(credentials.Username);
            arguments.Add("--password");
            arguments.Add(credentials.Password);

            return await _cli.RunRawAsync(arguments, repository.WorkingCopyPath, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    public async Task SetIgnoreAsync(
        RepoConfig repository,
        IEnumerable<string> patterns,
        Action<string>? log = null,
        CancellationToken cancellationToken = default)
    {
        var ignoreFile = Path.Combine(_paths.TempDirectory, $"ignore-{Guid.NewGuid():N}.txt");
        await File.WriteAllLinesAsync(ignoreFile, patterns, Utf8NoBom, cancellationToken).ConfigureAwait(false);
        try
        {
            await ExecuteAsync(
                repository.Id,
                SvnCommandBuilder.PropSetIgnore(repository.WorkingCopyPath, ignoreFile),
                repository.WorkingCopyPath,
                log,
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            TryDelete(ignoreFile);
        }
    }

    public async Task<string> GetIgnoreAsync(
        RepoConfig repository,
        Action<string>? log = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await ExecuteAsync(
                repository.Id,
                SvnCommandBuilder.PropGetIgnore(repository.WorkingCopyPath),
                repository.WorkingCopyPath,
                log,
                cancellationToken).ConfigureAwait(false);
            return result.StandardOutput;
        }
        catch (SvnCommandException)
        {
            return string.Empty;
        }
    }

    /// <summary>
    /// 使用 svnversion 获取工作副本整体版本（根目录的 BASE 可能停在较低版本，不能代表整个工作副本）。
    /// </summary>
    public async Task<long> GetWorkingCopyRevisionAsync(
        RepoConfig repository,
        Action<string>? log = null,
        CancellationToken cancellationToken = default)
    {
        var svnVersionExe = ToolLocator.FindSvnVersion(_cli.ExecutablePath);
        if (svnVersionExe is not null)
        {
            try
            {
                var result = await _cli.RunToolAsync(
                    svnVersionExe,
                    [repository.WorkingCopyPath],
                    repository.WorkingCopyPath,
                    cancellationToken).ConfigureAwait(false);

                var revision = ParseSvnVersion(result.StandardOutput);
                if (revision > 0)
                {
                    return revision;
                }
            }
            catch (SvnCommandException ex)
            {
                log?.Invoke("svnversion 执行失败，改用 svn info：" + ex.Message);
            }
        }

        var info = await GetInfoAsync(repository.WorkingCopyPath, repository.Id, log, cancellationToken)
            .ConfigureAwait(false);
        return info.Revision;
    }

    public static long ParseSvnVersion(string output)
    {
        var text = output.Trim();
        if (text.Length == 0)
        {
            return 0;
        }

        var max = 0L;
        foreach (var part in text.Split(':'))
        {
            var digits = new string(part.Where(char.IsDigit).ToArray());
            if (digits.Length > 0
                && long.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                && value > max)
            {
                max = value;
            }
        }

        return max;
    }

    public async Task<long> GetHeadRevisionAsync(
        RepoConfig repository,
        Action<string>? log = null,
        CancellationToken cancellationToken = default)
    {
        var info = await GetInfoAsync(repository.WorkingCopyPath, repository.Id, log, cancellationToken)
            .ConfigureAwait(false);
        return info.Revision;
    }

    private static bool ShouldPassTargetsInline(IReadOnlyCollection<string> targets)
    {
        if (targets.Count > InlineTargetLimit)
        {
            return false;
        }

        var totalLength = 0;
        foreach (var target in targets)
        {
            totalLength += target.Length + 3;
            if (totalLength > InlineTargetLengthLimit)
            {
                return false;
            }
        }

        return true;
    }

    private async Task<SvnCommandResult> ExecuteTargetsAsync(
        RepoConfig repository,
        Func<IEnumerable<string>, List<string>> inlineArgumentFactory,
        Func<string, List<string>> fileArgumentFactory,
        IReadOnlyCollection<string> targets,
        Action<string>? log,
        CancellationToken cancellationToken)
    {
        if (targets.Count == 0)
        {
            throw new InvalidOperationException("请先选择文件。");
        }

        if (ShouldPassTargetsInline(targets))
        {
            return await ExecuteAsync(
                repository.Id,
                inlineArgumentFactory(targets),
                repository.WorkingCopyPath,
                log,
                cancellationToken).ConfigureAwait(false);
        }

        var targetsFile = Path.Combine(_paths.TempDirectory, $"targets-{Guid.NewGuid():N}.txt");
        // svn 在 Windows 上按系统 ANSI 代码页读取 --targets 文件，必须使用本地编码写入
        await File.WriteAllLinesAsync(targetsFile, targets, SvnCli.AnsiEncoding, cancellationToken)
            .ConfigureAwait(false);

        try
        {
            return await ExecuteAsync(
                repository.Id,
                fileArgumentFactory(targetsFile),
                repository.WorkingCopyPath,
                log,
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            TryDelete(targetsFile);
        }
    }

    private async Task<SvnCommandResult> ExecuteAsync(
        string? repositoryId,
        IReadOnlyList<string> arguments,
        string? workingDirectory,
        Action<string>? log,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _cli.RunAsync(
                arguments,
                workingDirectory,
                credentials: null,
                onOutput: log,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (SvnAuthRequiredException) when (!string.IsNullOrWhiteSpace(repositoryId))
        {
            var credentials = _credentials.Get(repositoryId);
            if (credentials is null)
            {
                throw;
            }

            log?.Invoke("检测到认证失败，正在使用已保存的凭据重试……");
            return await _cli.RunAsync(
                arguments,
                workingDirectory,
                credentials,
                log,
                cancellationToken).ConfigureAwait(false);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // 临时文件删除失败不影响主流程
        }
    }

    public static long ParseCommittedRevision(string output)
    {
        var match = Regex.Match(output, @"revision\s+(\d+)", RegexOptions.IgnoreCase);
        if (!match.Success)
        {
            match = Regex.Match(output, @"(\d+)\s*$", RegexOptions.Multiline);
        }

        return match.Success && long.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var revision)
            ? revision
            : 0;
    }
}
