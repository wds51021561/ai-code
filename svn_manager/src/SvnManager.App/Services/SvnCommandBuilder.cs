using System.Globalization;

namespace SvnManager.App.Services;

public static class SvnCommandBuilder
{
    public const string AcceptPostpone = "postpone";

    public const string AcceptWorking = "working";

    public static List<string> Info(string path) =>
    [
        "info",
        "--xml",
        path,
    ];

    public static List<string> Status(string path, bool checkRemote)
    {
        var args = new List<string> { "status", "--xml" };
        if (checkRemote)
        {
            args.Add("-u");
        }

        args.Add(path);
        return args;
    }

    public static List<string> Update(string path, long? revision = null)
    {
        var args = new List<string> { "update", "--accept", AcceptPostpone };
        if (revision.HasValue)
        {
            args.Add("-r");
            args.Add(revision.Value.ToString(CultureInfo.InvariantCulture));
        }

        args.Add(path);
        return args;
    }

    public static List<string> Cleanup(string path, bool removeUnversioned = false, bool removeIgnored = false)
    {
        var args = new List<string> { "cleanup" };
        if (removeUnversioned)
        {
            args.Add("--remove-unversioned");
        }

        if (removeIgnored)
        {
            args.Add("--remove-ignored");
        }

        args.Add(path);
        return args;
    }

    public static List<string> Commit(string targetsFile, string messageFile) =>
    [
        "commit",
        "--encoding",
        "UTF-8",
        "--targets",
        targetsFile,
        "-F",
        messageFile,
    ];

    public static List<string> Commit(IEnumerable<string> targets, string messageFile) =>
        ["commit", "--encoding", "UTF-8", "-F", messageFile, .. targets];

    public static List<string> Revert(string targetsFile) =>
    [
        "revert",
        "--targets",
        targetsFile,
    ];

    public static List<string> Revert(IEnumerable<string> targets) => ["revert", .. targets];

    public static List<string> Add(string targetsFile) =>
    [
        "add",
        "--targets",
        targetsFile,
    ];

    public static List<string> Add(IEnumerable<string> targets) => ["add", .. targets];

    public static List<string> Delete(string targetsFile) =>
    [
        "delete",
        "--force",
        "--targets",
        targetsFile,
    ];

    public static List<string> Delete(IEnumerable<string> targets) => ["delete", "--force", .. targets];

    public static List<string> Resolve(string path, string accept = AcceptWorking) =>
    [
        "resolve",
        "--accept",
        accept,
        path,
    ];

    public static List<string> Log(string path, int limit, long? startRevision = null, long? endRevision = null)
    {
        var args = new List<string> { "log", "--xml", "-v", "-l", limit.ToString(CultureInfo.InvariantCulture) };
        if (startRevision.HasValue || endRevision.HasValue)
        {
            var from = startRevision?.ToString(CultureInfo.InvariantCulture) ?? "1";
            var to = endRevision?.ToString(CultureInfo.InvariantCulture) ?? "HEAD";
            args.Add("-r");
            args.Add($"{from}:{to}");
        }
        else
        {
            // 工作副本根目录常停留在较低的基线版本，默认 BASE:1 会漏掉子路径的提交
            args.Add("-r");
            args.Add("HEAD:1");
        }

        args.Add(path);
        return args;
    }

    public static List<string> Cat(string path, string revision) =>
    [
        "cat",
        "-r",
        revision,
        path,
    ];

    public static List<string> PropSetIgnore(string path, string ignoreFile) =>
    [
        "propset",
        "svn:ignore",
        "--encoding",
        "UTF-8",
        "-F",
        ignoreFile,
        path,
    ];

    public static List<string> PropGetIgnore(string path) =>
    [
        "propget",
        "svn:ignore",
        path,
    ];
}
