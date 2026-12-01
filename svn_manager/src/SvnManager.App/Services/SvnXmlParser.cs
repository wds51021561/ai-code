using System.Globalization;
using System.IO;
using System.Xml.Linq;
using SvnManager.App.Models;

namespace SvnManager.App.Services;

public sealed class SvnXmlParser
{
    public SvnInfo ParseInfo(string xml, string fallbackPath)
    {
        var document = XDocument.Parse(xml);
        var entry = document.Root?.Element("entry")
            ?? throw new FormatException("svn info 输出缺少 <entry> 节点。");

        var repository = entry.Element("repository");
        var commit = entry.Element("commit");

        return new SvnInfo
        {
            Path = (string?)entry.Attribute("path") ?? fallbackPath,
            Kind = (string?)entry.Attribute("kind") ?? string.Empty,
            Revision = ParseLong((string?)entry.Attribute("revision")),
            Url = (string?)entry.Element("url") ?? string.Empty,
            RepositoryRoot = (string?)repository?.Element("root") ?? string.Empty,
            RelativeUrl = (string?)entry.Element("relative-url"),
            LastChangedRevision = ParseLong((string?)commit?.Attribute("revision")),
            LastChangedAuthor = (string?)commit?.Element("author"),
            LastChangedDate = ParseDate((string?)commit?.Element("date")),
        };
    }

    public IReadOnlyList<SvnStatusEntry> ParseStatus(string xml, string workingCopyRoot)
    {
        var document = XDocument.Parse(xml);
        var result = new List<SvnStatusEntry>();

        foreach (var entry in document.Descendants("entry"))
        {
            var path = (string?)entry.Attribute("path");
            if (string.IsNullOrWhiteSpace(path))
            {
                continue;
            }

            var wcStatus = entry.Element("wc-status");
            var itemStatus = SvnStatusEntry.Parse((string?)wcStatus?.Attribute("item"));
            var propsStatus = SvnStatusEntry.Parse((string?)wcStatus?.Attribute("props"));
            var treeConflicted = string.Equals(
                (string?)wcStatus?.Attribute("tree-conflicted"),
                "true",
                StringComparison.OrdinalIgnoreCase);

            if (treeConflicted && itemStatus != SvnStatusKind.Conflicted)
            {
                itemStatus = SvnStatusKind.Conflicted;
            }

            if (itemStatus == SvnStatusKind.None && propsStatus == SvnStatusKind.None)
            {
                continue;
            }

            result.Add(new SvnStatusEntry
            {
                Path = path,
                RelativePath = BuildRelativePath(workingCopyRoot, path),
                ItemStatus = itemStatus,
                PropsStatus = propsStatus,
                CopyFromUrl = (string?)wcStatus?.Attribute("copied-from-url"),
                Revision = TryParseLong((string?)wcStatus?.Attribute("revision")),
            });
        }

        return result
            .OrderBy(e => e.RelativePath, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public IReadOnlyList<SvnLogEntry> ParseLog(string xml)
    {
        var document = XDocument.Parse(xml);
        var result = new List<SvnLogEntry>();

        foreach (var logEntry in document.Descendants("logentry"))
        {
            var revision = ParseLong((string?)logEntry.Attribute("revision"));
            var paths = logEntry.Element("paths")?.Elements("path")
                .Select(path => new SvnChangedPath
                {
                    Action = (string?)path.Attribute("action") ?? string.Empty,
                    Path = path.Value,
                    CopyFromPath = (string?)path.Attribute("copyfrom-path"),
                    CopyFromRevision = TryParseLong((string?)path.Attribute("copyfrom-rev")),
                })
                .ToList() ?? [];

            result.Add(new SvnLogEntry
            {
                Revision = revision,
                Author = (string?)logEntry.Element("author") ?? string.Empty,
                Date = ParseDate((string?)logEntry.Element("date")),
                Message = (string?)logEntry.Element("msg") ?? string.Empty,
                ChangedPaths = paths,
            });
        }

        return result;
    }

    public string ParsePropertyValue(string xml)
    {
        var document = XDocument.Parse(xml);
        return document.Root?.Value ?? string.Empty;
    }

    private static string BuildRelativePath(string workingCopyRoot, string absolutePath)
    {
        try
        {
            var relative = Path.GetRelativePath(workingCopyRoot, absolutePath);
            return relative.StartsWith("..", StringComparison.Ordinal) ? absolutePath : relative;
        }
        catch (Exception)
        {
            return absolutePath;
        }
    }

    private static long ParseLong(string? value) =>
        long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;

    private static long? TryParseLong(string? value) =>
        long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;

    private static DateTimeOffset? ParseDate(string? value) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed
            : null;
}
