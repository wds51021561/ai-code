using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using SvnManager.App.Models;

namespace SvnManager.App.Services;

public sealed class SvnCli
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private static readonly Regex ErrorCodeRegex = new(@"[EW]\d{6}", RegexOptions.Compiled);

    static SvnCli()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        AnsiEncoding = CreateAnsiEncoding();
    }

    /// <summary>
    /// svn.exe 在 Windows 上除 --xml 输出外，均使用系统 ANSI 代码页（中文系统为 GBK）。
    /// </summary>
    public static Encoding AnsiEncoding { get; }

    public string ExecutablePath { get; set; } = "svn.exe";

    public TimeSpan DefaultTimeout { get; set; } = TimeSpan.FromMinutes(10);

    public Task<SvnCommandResult> RunAsync(
        IReadOnlyList<string> arguments,
        string? workingDirectory = null,
        SvnCredentials? credentials = null,
        Action<string>? onOutput = null,
        CancellationToken cancellationToken = default) =>
        RunCoreAsync(
            ExecutablePath,
            arguments,
            includeNonInteractive: true,
            workingDirectory,
            credentials,
            onOutput,
            cancellationToken);

    /// <summary>
    /// 执行同目录下的其他 SVN 工具（如 svnversion.exe），这些工具不识别 --non-interactive。
    /// </summary>
    public Task<SvnCommandResult> RunToolAsync(
        string executablePath,
        IReadOnlyList<string> arguments,
        string? workingDirectory = null,
        CancellationToken cancellationToken = default) =>
        RunCoreAsync(
            executablePath,
            arguments,
            includeNonInteractive: false,
            workingDirectory,
            credentials: null,
            onOutput: null,
            cancellationToken);

    private async Task<SvnCommandResult> RunCoreAsync(
        string executablePath,
        IReadOnlyList<string> arguments,
        bool includeNonInteractive,
        string? workingDirectory,
        SvnCredentials? credentials,
        Action<string>? onOutput,
        CancellationToken cancellationToken)
    {
        var usesXml = arguments.Any(argument =>
            string.Equals(argument, "--xml", StringComparison.OrdinalIgnoreCase));

        var fullArguments = new List<string>(arguments);
        if (includeNonInteractive)
        {
            fullArguments.Add("--non-interactive");
        }

        if (credentials is not null)
        {
            fullArguments.Add("--username");
            fullArguments.Add(credentials.Username);
            fullArguments.Add("--password");
            fullArguments.Add(credentials.Password);
        }

        var displayArguments = MaskArguments(fullArguments);
        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            StandardOutputEncoding = usesXml ? Utf8NoBom : AnsiEncoding,
            StandardErrorEncoding = AnsiEncoding,
        };

        foreach (var argument in fullArguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        if (!string.IsNullOrWhiteSpace(workingDirectory) && Directory.Exists(workingDirectory))
        {
            startInfo.WorkingDirectory = workingDirectory;
        }

        var stopwatch = Stopwatch.StartNew();
        var standardOutput = new StringBuilder();
        var standardError = new StringBuilder();

        using var timeoutSource = new CancellationTokenSource(DefaultTimeout);
        using var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);

        using var process = new Process { StartInfo = startInfo };

        try
        {
            process.Start();
        }
        catch (Exception ex)
        {
            throw new SvnCommandException(
                $"无法启动程序：{executablePath}（{ex.Message}）。请在设置中指定 svn.exe 的正确路径。",
                new SvnCommandResult
                {
                    Arguments = displayArguments,
                    ExitCode = -1,
                    StandardError = ex.Message,
                });
        }

        process.StandardInput.Close();

        var outputTask = ReadStreamAsync(process.StandardOutput, standardOutput, onOutput, linkedSource.Token);
        var errorTask = ReadStreamAsync(process.StandardError, standardError, onOutput, linkedSource.Token);

        try
        {
            await process.WaitForExitAsync(linkedSource.Token).ConfigureAwait(false);
            await Task.WhenAll(outputTask, errorTask).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            await DrainAsync(outputTask, errorTask).ConfigureAwait(false);

            if (!cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException(
                    $"命令执行超时（{DefaultTimeout.TotalMinutes:0} 分钟）：{displayArguments}");
            }

            throw;
        }

        stopwatch.Stop();

        var result = new SvnCommandResult
        {
            Arguments = displayArguments,
            ExitCode = process.ExitCode,
            StandardOutput = standardOutput.ToString(),
            StandardError = standardError.ToString(),
            Duration = stopwatch.Elapsed,
        };

        if (!result.Success)
        {
            ThrowCommandException(result);
        }

        return result;
    }

    /// <summary>
    /// 直接返回 stdout 原始字节，用于 svn cat 读取文件内容，避免文本编码破坏文件。
    /// </summary>
    public async Task<byte[]> RunRawAsync(
        IReadOnlyList<string> arguments,
        string? workingDirectory = null,
        CancellationToken cancellationToken = default)
    {
        var fullArguments = new List<string>(arguments) { "--non-interactive" };
        var displayArguments = MaskArguments(fullArguments);
        var startInfo = new ProcessStartInfo
        {
            FileName = ExecutablePath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            StandardErrorEncoding = AnsiEncoding,
        };

        foreach (var argument in fullArguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        if (!string.IsNullOrWhiteSpace(workingDirectory) && Directory.Exists(workingDirectory))
        {
            startInfo.WorkingDirectory = workingDirectory;
        }

        using var timeoutSource = new CancellationTokenSource(DefaultTimeout);
        using var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);
        using var process = new Process { StartInfo = startInfo };

        try
        {
            process.Start();
        }
        catch (Exception ex)
        {
            throw new SvnCommandException(
                $"无法启动 svn 可执行文件：{ExecutablePath}（{ex.Message}）。",
                new SvnCommandResult
                {
                    Arguments = displayArguments,
                    ExitCode = -1,
                    StandardError = ex.Message,
                });
        }

        process.StandardInput.Close();

        using var buffer = new MemoryStream();
        var errorTask = process.StandardError.ReadToEndAsync(linkedSource.Token);

        try
        {
            await process.StandardOutput.BaseStream.CopyToAsync(buffer, linkedSource.Token).ConfigureAwait(false);
            await process.WaitForExitAsync(linkedSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            if (!cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException($"命令执行超时（{DefaultTimeout.TotalMinutes:0} 分钟）：{displayArguments}");
            }

            throw;
        }

        var standardError = await errorTask.ConfigureAwait(false);

        if (process.ExitCode != 0)
        {
            ThrowCommandException(new SvnCommandResult
            {
                Arguments = displayArguments,
                ExitCode = process.ExitCode,
                StandardError = standardError,
            });
        }

        return buffer.ToArray();
    }

    private static Encoding CreateAnsiEncoding()
    {
        try
        {
            var codePage = (int)GetACP();
            return codePage == 65001 ? Utf8NoBom : Encoding.GetEncoding(codePage);
        }
        catch (Exception)
        {
            return Utf8NoBom;
        }
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern uint GetACP();

    private static async Task ReadStreamAsync(
        StreamReader reader,
        StringBuilder sink,
        Action<string>? onOutput,
        CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                if (line is null)
                {
                    break;
                }

                sink.AppendLine(line);
                onOutput?.Invoke(line);
            }
        }
        catch (OperationCanceledException)
        {
            // 进程被终止时读取会中断，交由上层处理
        }
        catch (ObjectDisposedException)
        {
            // 进程句柄已释放
        }
    }

    private static async Task DrainAsync(params Task[] tasks)
    {
        try
        {
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // 忽略终止阶段的读取异常
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(5000);
            }
        }
        catch (Exception)
        {
            // 进程可能已退出
        }
    }

    private static void ThrowCommandException(SvnCommandResult result)
    {
        var errorText = result.StandardError;
        if (string.IsNullOrWhiteSpace(errorText))
        {
            errorText = result.StandardOutput;
        }

        var codeMatch = ErrorCodeRegex.Match(errorText);
        var code = codeMatch.Success ? codeMatch.Value : string.Empty;
        var message = ExtractMessage(errorText);

        if (code is "E170001" or "E215004" or "E170013" or "E175013"
            || errorText.Contains("Authentication failed", StringComparison.OrdinalIgnoreCase)
            || errorText.Contains("authorization failed", StringComparison.OrdinalIgnoreCase)
            || errorText.Contains("Could not authenticate", StringComparison.OrdinalIgnoreCase))
        {
            throw new SvnAuthRequiredException(
                $"SVN 认证失败，请填写该仓库的账号密码。{Environment.NewLine}{message}",
                result)
            {
                ErrorCode = code,
            };
        }

        if (code == "E155004"
            || errorText.Contains("is already locked", StringComparison.OrdinalIgnoreCase)
            || errorText.Contains("Working copy locked", StringComparison.OrdinalIgnoreCase)
            || errorText.Contains("run 'svn cleanup'", StringComparison.OrdinalIgnoreCase))
        {
            throw new WorkingCopyLockedException(
                $"工作副本被锁定，请先对该仓库执行“清理（cleanup）”。{Environment.NewLine}{message}",
                result)
            {
                ErrorCode = code,
            };
        }

        throw new SvnCommandException(
            $"命令执行失败（退出码 {result.ExitCode}）：{message}",
            result)
        {
            ErrorCode = code,
        };
    }

    private static string ExtractMessage(string errorText)
    {
        var lines = errorText
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.TrimEnd('\r').Trim())
            .Where(line => line.Length > 0)
            .ToList();

        return lines.Count == 0 ? "未知错误" : string.Join(Environment.NewLine, lines.Take(4));
    }

    private static string MaskArguments(IReadOnlyList<string> arguments)
    {
        var builder = new List<string>(arguments.Count);
        for (var i = 0; i < arguments.Count; i++)
        {
            if (arguments[i] is "--password" && i + 1 < arguments.Count)
            {
                builder.Add("--password");
                builder.Add("******");
                i++;
                continue;
            }

            builder.Add(arguments[i]);
        }

        return string.Join(' ', builder.Select(Quote));
    }

    private static string Quote(string value) =>
        value.Contains(' ') ? $"\"{value}\"" : value;
}
