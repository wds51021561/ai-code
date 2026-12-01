using SvnManager.App.Models;
using SvnManager.App.Services;

namespace SvnManager.Tests;

public class SvnXmlParserTests
{
    private readonly SvnXmlParser _parser = new();

    private const string StatusXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <status>
        <target path="D:\wc">
        <entry path="D:\wc\a.txt">
        <wc-status props="none" item="modified" revision="5" />
        </entry>
        <entry path="D:\wc\b.txt">
        <wc-status props="none" item="conflicted" revision="5" tree-conflicted="true" />
        </entry>
        <entry path="D:\wc\new.txt">
        <wc-status props="none" item="unversioned" />
        </entry>
        <entry path="D:\wc\gone.txt">
        <wc-status props="none" item="missing" revision="4" />
        </entry>
        </target>
        </status>
        """;

    [Fact]
    public void ParseStatus_MapsStatusKinds()
    {
        var entries = _parser.ParseStatus(StatusXml, @"D:\wc");

        Assert.Equal(4, entries.Count);

        var modified = Assert.Single(entries, entry => entry.RelativePath == "a.txt");
        Assert.Equal(SvnStatusKind.Modified, modified.ItemStatus);
        Assert.Equal(5, modified.Revision);

        var conflicted = Assert.Single(entries, entry => entry.RelativePath == "b.txt");
        Assert.Equal(SvnStatusKind.Conflicted, conflicted.ItemStatus);
        Assert.True(conflicted.IsConflicted);

        var unversioned = Assert.Single(entries, entry => entry.RelativePath == "new.txt");
        Assert.Equal(SvnStatusKind.Unversioned, unversioned.ItemStatus);
        Assert.True(unversioned.IsUnversioned);

        var missing = Assert.Single(entries, entry => entry.RelativePath == "gone.txt");
        Assert.Equal(SvnStatusKind.Missing, missing.ItemStatus);
    }

    [Fact]
    public void ParseStatus_SkipsNormalEntries()
    {
        const string xml = """
            <status>
            <target path="D:\wc">
            <entry path="D:\wc\a.txt">
            <wc-status props="none" item="normal" revision="5" />
            </entry>
            </target>
            </status>
            """;

        var entries = _parser.ParseStatus(xml, @"D:\wc");

        Assert.Empty(entries);
    }

    [Fact]
    public void ParseStatus_TreeConflictWithoutConflictedItem_IsTreatedAsConflict()
    {
        const string xml = """
            <status>
            <target path="D:\wc">
            <entry path="D:\wc\dir">
            <wc-status props="none" item="modified" revision="5" tree-conflicted="true" />
            </entry>
            </target>
            </status>
            """;

        var entries = _parser.ParseStatus(xml, @"D:\wc");

        var entry = Assert.Single(entries);
        Assert.True(entry.IsConflicted);
    }

    [Fact]
    public void ParseInfo_ReadsRepositoryAndRevision()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <info>
            <entry kind="dir" path="D:\wc" revision="18">
            <url>https://svn.example.com/repo/trunk</url>
            <relative-url>^/trunk</relative-url>
            <repository>
            <root>https://svn.example.com/repo</root>
            <uuid>6f4c0b7c-0000-0000-0000-000000000000</uuid>
            </repository>
            <commit revision="17">
            <author>alice</author>
            <date>2024-05-01T10:00:00.000000Z</date>
            </commit>
            </entry>
            </info>
            """;

        var info = _parser.ParseInfo(xml, @"D:\wc");

        Assert.Equal(@"D:\wc", info.Path);
        Assert.Equal("dir", info.Kind);
        Assert.Equal(18, info.Revision);
        Assert.Equal("https://svn.example.com/repo/trunk", info.Url);
        Assert.Equal("https://svn.example.com/repo", info.RepositoryRoot);
        Assert.Equal("^/trunk", info.RelativeUrl);
        Assert.Equal(17, info.LastChangedRevision);
        Assert.Equal("alice", info.LastChangedAuthor);
        Assert.NotNull(info.LastChangedDate);
    }

    [Fact]
    public void ParseLog_ReadsEntriesAndChangedPaths()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <log>
            <logentry revision="12">
            <author>bob</author>
            <date>2024-06-01T08:30:00.000000Z</date>
            <paths>
            <path action="M" kind="file">/trunk/a.txt</path>
            <path action="A" kind="file" copyfrom-path="/trunk/b.txt" copyfrom-rev="11">/trunk/c.txt</path>
            </paths>
            <msg>修复:Bug &amp; 优化</msg>
            </logentry>
            <logentry revision="11">
            <author>alice</author>
            <date>2024-05-30T02:00:00.000000Z</date>
            <msg>初始化</msg>
            </logentry>
            </log>
            """;

        var logs = _parser.ParseLog(xml);

        Assert.Equal(2, logs.Count);
        Assert.Equal(12, logs[0].Revision);
        Assert.Equal("bob", logs[0].Author);
        Assert.Equal("修复:Bug & 优化", logs[0].Message);
        Assert.Equal(2, logs[0].ChangedPaths.Count);
        Assert.Equal("M", logs[0].ChangedPaths[0].Action);
        Assert.Equal("/trunk/c.txt", logs[0].ChangedPaths[1].Path);
        Assert.Equal(11, logs[0].ChangedPaths[1].CopyFromRevision);
        Assert.Equal("初始化", logs[1].Summary);
        Assert.Empty(logs[1].ChangedPaths);
    }

    [Fact]
    public void ParseStatus_HandlesChinesePaths()
    {
        const string xml = """
            <status>
            <target path="D:\工作副本">
            <entry path="D:\工作副本\需求文档.txt">
            <wc-status props="none" item="modified" revision="3" />
            </entry>
            </target>
            </status>
            """;

        var entries = _parser.ParseStatus(xml, @"D:\工作副本");

        var entry = Assert.Single(entries);
        Assert.Equal("需求文档.txt", entry.RelativePath);
    }
}
