using System.Diagnostics;
using System.IO;
using System.Text;
using SvnManager.App.Models;

namespace SvnManager.App.Services;

public sealed class TortoiseIntegration(SvnRepositoryService svnService, AppPaths paths)
{
    public async Task<bool> OpenConflictMergeAsync(
        RepoConfig repository,
        SvnStatusEntry entry,
        string? tortoiseMergePath,
        Action<string>? log = null,
        CancellationToken cancellationToken = default)
    {
        var executable = !string.IsNullOrWhiteSpace(tortoiseMergePath) && File.Exists(tortoiseMergePath)
            ? tortoiseMergePath
            : ToolLocator.FindTortoiseMerge(null);

        if (executable is null)
        {
            log?.Invoke("未找到 TortoiseMerge.exe，请在设置中指定合并工具路径。");
            return false;
        }

        var workingFile = entry.Path;
        if (!File.Exists(workingFile))
        {
            log?.Invoke($"文件不存在，无法合并：{workingFile}");
            return false;
        }

        var directory = Path.GetDirectoryName(workingFile) ?? repository.WorkingCopyPath;
        var fileName = Path.GetFileName(workingFile);
        var baseFile = Path.Combine(paths.TempDirectory, $"{Guid.NewGuid():N}-base-{fileName}");
        var mineFile = Path.Combine(paths.TempDirectory, $"{Guid.NewGuid():N}-mine-{fileName}");
        var theirsFile = Path.Combine(paths.TempDirectory, $"{Guid.NewGuid():N}-theirs-{fileName}");

        try
        {
            var baseContent = await svnService.CatAsync(repository, workingFile, "BASE", log, cancellationToken)
                .ConfigureAwait(false);
            await File.WriteAllBytesAsync(baseFile, baseContent, cancellationToken).ConfigureAwait(false);

            var conflictMine = workingFile + ".mine";
            if (File.Exists(conflictMine))
            {
                File.Copy(conflictMine, mineFile, overwrite: true);
            }
            else
            {
                File.Copy(workingFile, mineFile, overwrite: true);
                log?.Invoke("未找到 .mine 冲突副本，已将当前工作文件作为“我的版本”。");
            }

            var theirsCandidate = FindLatestTheirsFile(directory, fileName);
            if (theirsCandidate is not null)
            {
                File.Copy(theirsCandidate, theirsFile, overwrite: true);
            }
            else
            {
                var headContent = await svnService.CatAsync(repository, workingFile, "HEAD", log, cancellationToken)
                    .ConfigureAwait(false);
                await File.WriteAllBytesAsync(theirsFile, headContent, cancellationToken)
                    .ConfigureAwait(false);
                log?.Invoke("未找到 .rXXX 冲突副本，已使用 HEAD 版本作为“对方版本”。");
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = executable,
                UseShellExecute = false,
            };
            startInfo.ArgumentList.Add($"/base:{baseFile}");
            startInfo.ArgumentList.Add($"/mine:{mineFile}");
            startInfo.ArgumentList.Add($"/theirs:{theirsFile}");
            startInfo.ArgumentList.Add($"/merged:{workingFile}");

            Process.Start(startInfo);
            log?.Invoke($"已启动 TortoiseMerge 解决冲突：{entry.RelativePath}");
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log?.Invoke($"启动合并工具失败：{ex.Message}");
            return false;
        }
    }

    public bool OpenDiff(
        string path,
        long? startRevision = null,
        long? endRevision = null,
        Action<string>? log = null)
    {
        var executable = ToolLocator.FindTortoiseProc();
        if (executable is null)
        {
            log?.Invoke("未找到 TortoiseProc.exe，无法打开差异视图。");
            return false;
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
        };
        startInfo.ArgumentList.Add("/command:diff");
        startInfo.ArgumentList.Add($"/path:{path}");
        if (startRevision.HasValue)
        {
            startInfo.ArgumentList.Add($"/startrev:{startRevision.Value}");
        }

        if (endRevision.HasValue)
        {
            startInfo.ArgumentList.Add($"/endrev:{endRevision.Value}");
        }

        Process.Start(startInfo);
        log?.Invoke($"已打开差异视图：{path}");
        return true;
    }

    public void OpenInExplorer(string path)
    {
        var target = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
        if (string.IsNullOrWhiteSpace(target) || !Directory.Exists(target))
        {
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{target}\"",
            UseShellExecute = false,
        });
    }

    private static string? FindLatestTheirsFile(string directory, string fileName)
    {
        try
        {
            return Directory
                .EnumerateFiles(directory, fileName + ".r*")
                .Select(path => new { path, revision = ParseRevision(path) })
                .OrderByDescending(item => item.revision)
                .Select(item => item.path)
                .FirstOrDefault();
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static long ParseRevision(string path)
    {
        var suffix = Path.GetFileName(path).Split(".r").LastOrDefault();
        return long.TryParse(suffix, out var revision) ? revision : 0;
    }
}
