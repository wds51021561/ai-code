using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace SvnManager.App.Services;

/// <summary>
/// 解析工作副本根目录下的 .gitignore，并按 Git 的常见规则判断文件是否应被忽略。
/// 仅用于界面过滤，不会修改 SVN 属性或工作副本文件。
/// </summary>
public sealed class GitIgnoreMatcher
{
    public static GitIgnoreMatcher Empty { get; } = new([]);

    private readonly IReadOnlyList<GitIgnoreRule> _rules;

    private GitIgnoreMatcher(IReadOnlyList<GitIgnoreRule> rules)
    {
        _rules = rules;
    }

    public bool HasRules => _rules.Count > 0;

    public static GitIgnoreMatcher Load(string workingCopyRoot) =>
        Parse(ReadLines(workingCopyRoot));

    /// <summary>读取工作副本根目录 .gitignore 的原始行，供组合规则集追加使用。</summary>
    public static IReadOnlyList<string> ReadLines(string workingCopyRoot)
    {
        try
        {
            var path = Path.Combine(workingCopyRoot, ".gitignore");
            return File.Exists(path) ? File.ReadAllLines(path) : [];
        }
        catch (IOException)
        {
            return [];
        }
        catch (UnauthorizedAccessException)
        {
            return [];
        }
    }

    public static GitIgnoreMatcher Parse(IEnumerable<string> lines)
    {
        var rules = new List<GitIgnoreRule>();
        foreach (var rawLine in lines)
        {
            var line = rawLine.TrimEnd();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            var negated = false;
            if (line.StartsWith("\\#", StringComparison.Ordinal)
                || line.StartsWith("\\!", StringComparison.Ordinal))
            {
                line = line[1..];
            }
            else if (line.StartsWith('!'))
            {
                negated = true;
                line = line[1..];
            }

            if (line.Length == 0)
            {
                continue;
            }

            var directoryOnly = line.EndsWith('/');
            if (directoryOnly)
            {
                line = line[..^1];
            }

            var anchored = line.StartsWith('/');
            if (anchored)
            {
                line = line[1..];
            }

            if (line.Length == 0)
            {
                continue;
            }

            Regex regex;
            try
            {
                regex = BuildRegex(line);
            }
            catch (ArgumentException)
            {
                continue;
            }

            rules.Add(new GitIgnoreRule
            {
                Negated = negated,
                DirectoryOnly = directoryOnly,
                MatchBasename = !anchored && !line.Contains('/'),
                Regex = regex,
            });
        }

        return new GitIgnoreMatcher(rules);
    }

    public bool IsIgnored(string relativePath, bool isDirectory = false)
    {
        var path = relativePath.Replace('\\', '/').Trim('/');
        if (path.Length == 0)
        {
            return false;
        }

        var segments = path.Split('/');

        // 父目录被忽略时，其下所有文件都不再显示（与 Git 无法重新包含被忽略目录子文件的规则一致）。
        for (var i = 1; i < segments.Length; i++)
        {
            if (IsPathIgnored(string.Join('/', segments, 0, i), isDirectory: true))
            {
                return true;
            }
        }

        return IsPathIgnored(path, isDirectory);
    }

    private bool IsPathIgnored(string path, bool isDirectory)
    {
        var ignored = false;
        foreach (var rule in _rules)
        {
            if (rule.Matches(path, isDirectory))
            {
                ignored = !rule.Negated;
            }
        }

        return ignored;
    }

    private static Regex BuildRegex(string pattern)
    {
        var builder = new StringBuilder("^");
        for (var i = 0; i < pattern.Length; i++)
        {
            var current = pattern[i];
            switch (current)
            {
                case '*':
                    if (i + 1 < pattern.Length && pattern[i + 1] == '*')
                    {
                        while (i + 1 < pattern.Length && pattern[i + 1] == '*')
                        {
                            i++;
                        }

                        if (i + 1 < pattern.Length && pattern[i + 1] == '/')
                        {
                            i++;
                            builder.Append("(?:.*/)?");
                        }
                        else
                        {
                            builder.Append(".*");
                        }
                    }
                    else
                    {
                        builder.Append("[^/]*");
                    }

                    break;

                case '?':
                    builder.Append("[^/]");
                    break;

                case '[':
                    i = AppendCharacterClass(builder, pattern, i);
                    break;

                default:
                    builder.Append(Regex.Escape(current.ToString()));
                    break;
            }
        }

        builder.Append('$');
        return new Regex(
            builder.ToString(),
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    }

    private static int AppendCharacterClass(StringBuilder builder, string pattern, int start)
    {
        var end = pattern.IndexOf(']', start + 1);
        if (end < 0)
        {
            builder.Append("\\[");
            return start;
        }

        var content = pattern[(start + 1)..end];
        if (content.Length == 0 || content == "!")
        {
            builder.Append(Regex.Escape($"[{content}]"));
            return end;
        }

        builder.Append('[');
        if (content[0] == '!')
        {
            builder.Append('^');
            content = content[1..];
        }
        else if (content[0] == '^')
        {
            builder.Append("\\^");
            content = content[1..];
        }

        foreach (var character in content)
        {
            if (character is '\\' or ']' or '[' or '^')
            {
                builder.Append('\\');
            }

            builder.Append(character);
        }

        builder.Append(']');
        return end;
    }

    private sealed class GitIgnoreRule
    {
        public required bool Negated { get; init; }

        public required bool DirectoryOnly { get; init; }

        public required bool MatchBasename { get; init; }

        public required Regex Regex { get; init; }

        public bool Matches(string path, bool isDirectory)
        {
            if (DirectoryOnly && !isDirectory)
            {
                return false;
            }

            var candidate = MatchBasename ? GetFileName(path) : path;
            return Regex.IsMatch(candidate);
        }

        private static string GetFileName(string path)
        {
            var index = path.LastIndexOf('/');
            return index >= 0 ? path[(index + 1)..] : path;
        }
    }
}
