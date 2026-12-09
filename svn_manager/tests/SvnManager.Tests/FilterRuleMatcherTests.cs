using System.IO;
using SvnManager.App.Models;
using SvnManager.App.Services;

namespace SvnManager.Tests;

public sealed class FilterRuleMatcherTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "svnmanager-filter-" + Guid.NewGuid().ToString("N"));

    public FilterRuleMatcherTests()
    {
        Directory.CreateDirectory(_root);
    }

    [Fact]
    public void GlobalRulesHideMatchingFiles()
    {
        var matcher = Create(globalFilter: ["*.log", "bin/"]);

        Assert.True(matcher.IsIgnored("app.log"));
        Assert.True(matcher.IsIgnored("src/bin/app.exe"));
        Assert.False(matcher.IsIgnored("src/app.cs"));
    }

    [Fact]
    public void ProjectRulesOverrideGlobalRules()
    {
        var matcher = Create(
            globalFilter: ["*.log"],
            projectFilter: ["!keep.log"]);

        Assert.True(matcher.IsIgnored("app.log"));
        Assert.False(matcher.IsIgnored("keep.log"));
    }

    [Fact]
    public void GitIgnoreOverridesInternalFilters()
    {
        var matcher = Create(
            gitIgnore: ["*.log"],
            globalFilter: ["!keep.log"]);

        Assert.True(matcher.IsIgnored("keep.log"));
    }

    [Fact]
    public void ExclusionRuleReincludesGitIgnoredFile()
    {
        var matcher = Create(
            gitIgnore: ["*.log"],
            globalExclusion: ["keep.log"]);

        Assert.True(matcher.IsIgnored("app.log"));
        Assert.False(matcher.IsIgnored("keep.log"));
    }

    [Fact]
    public void ExclusionRuleReincludesFileInsideIgnoredDirectory()
    {
        var matcher = Create(
            gitIgnore: ["build/"],
            projectExclusion: ["build/keep.txt"]);

        Assert.True(matcher.IsIgnored("build/other.txt"));
        Assert.False(matcher.IsIgnored("build/keep.txt"));
    }

    [Fact]
    public void ExclusionDirectoryReincludesAllChildren()
    {
        var matcher = Create(
            gitIgnore: ["build/"],
            projectExclusion: ["build/"]);

        Assert.False(matcher.IsIgnored("build/a.dll"));
        Assert.False(matcher.IsIgnored("build/sub/b.dll"));
    }

    [Fact]
    public void ExclusionRuleIgnoresLeadingBang()
    {
        var matcher = Create(
            gitIgnore: ["*.tmp"],
            globalExclusion: ["!keep.tmp"]);

        Assert.False(matcher.IsIgnored("keep.tmp"));
    }

    [Fact]
    public void NoRulesNeverIgnores()
    {
        var matcher = Create();

        Assert.False(matcher.HasRules);
        Assert.False(matcher.IsIgnored("anything.txt"));
    }

    [Fact]
    public void CommentsAndBlankLinesAreIgnored()
    {
        var matcher = Create(globalFilter: ["# comment", string.Empty, "*.bak"]);

        Assert.True(matcher.IsIgnored("a.bak"));
        Assert.False(matcher.IsIgnored("# comment"));
    }

    [Fact]
    public void CaseInsensitiveAndDirectoryRulesWork()
    {
        var matcher = Create(projectFilter: ["Cache/", "*.TMP"]);

        Assert.True(matcher.IsIgnored("cache", isDirectory: true));
        Assert.True(matcher.IsIgnored("CACHE/data.bin"));
        Assert.True(matcher.IsIgnored("a.tmp"));
    }

    [Fact]
    public void MayContainExcluded_OnlyDescendsRelevantDirectories()
    {
        var matcher = Create(projectExclusion: ["generated/keep.cs"]);

        Assert.True(matcher.MayContainExcluded("generated"));
        Assert.False(matcher.MayContainExcluded("generated/sub"));
        Assert.False(matcher.MayContainExcluded("node_modules"));
    }

    [Fact]
    public void MayContainExcluded_BasenameRuleMatchesAnyDepth()
    {
        var matcher = Create(globalExclusion: ["keep.log"]);

        Assert.True(matcher.MayContainExcluded("any/dir"));
    }

    [Fact]
    public void AddFilterRules_AppendsOnlyNewNonEmptyPatterns()
    {
        var config = new FilterRuleConfig { FilterRules = ["*.log"] };

        var added = config.AddFilterRules(["*.log", "bin/", "bin/", string.Empty]);

        Assert.Equal(1, added);
        Assert.Equal(["*.log", "bin/"], config.FilterRules);
    }

    private FilterRuleMatcher Create(
        string[]? gitIgnore = null,
        string[]? globalFilter = null,
        string[]? globalExclusion = null,
        string[]? projectFilter = null,
        string[]? projectExclusion = null)
    {
        if (gitIgnore is not null)
        {
            File.WriteAllLines(Path.Combine(_root, ".gitignore"), gitIgnore);
        }

        return FilterRuleMatcher.Create(
            _root,
            new FilterRuleConfig
            {
                FilterRules = ToList(globalFilter),
                ExclusionRules = ToList(globalExclusion),
            },
            new FilterRuleConfig
            {
                FilterRules = ToList(projectFilter),
                ExclusionRules = ToList(projectExclusion),
            });
    }

    private static List<string> ToList(string[]? values) => values is null ? [] : [.. values];

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
