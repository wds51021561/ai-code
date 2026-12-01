namespace SvnManager.App.Models;

public sealed class SvnCommandResult
{
    public string Arguments { get; init; } = string.Empty;

    public int ExitCode { get; init; }

    public string StandardOutput { get; init; } = string.Empty;

    public string StandardError { get; init; } = string.Empty;

    public TimeSpan Duration { get; init; }

    public bool Success => ExitCode == 0;
}

public class SvnCommandException : Exception
{
    public SvnCommandException(string message, SvnCommandResult result)
        : base(message)
    {
        Result = result;
    }

    public SvnCommandResult Result { get; }

    public int ExitCode => Result.ExitCode;

    public string ErrorCode { get; init; } = string.Empty;
}

public sealed class SvnAuthRequiredException : SvnCommandException
{
    public SvnAuthRequiredException(string message, SvnCommandResult result)
        : base(message, result)
    {
    }
}

public sealed class WorkingCopyLockedException : SvnCommandException
{
    public WorkingCopyLockedException(string message, SvnCommandResult result)
        : base(message, result)
    {
    }
}

public sealed record SvnCredentials(string Username, string Password);
