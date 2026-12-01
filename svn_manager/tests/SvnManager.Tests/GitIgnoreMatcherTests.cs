using System.IO;
using SvnManager.App.Services;

namespace SvnManager.Tests;

public class GitIgnoreMatcherTests
{
    [Fact]
    public void IgnoresFileAndDirectoryPatterns()
    {
        var matcher = GitIgnoreMatcher.Parse(["*.log", "bin/"]);

        Assert.True(matcher.IsIgnored("app.log"));
        Assert.True(matcher.IsIgnored("logs/app.log"));
        Assert.True(matcher.IsIgnored(@"bin\Debug\app.exe"));
        Assert.True(matcher.IsIgnored("bin", isDirectory: true));
        Assert.False(matcher.IsIgnored("bin"));
        Assert.False(matcher.IsIgnored("app.txt"));
    }

    [Fact]
    public void AnchoredPatternOnlyMatchesRepositoryRoot()
    {
        var matcher = GitIgnoreMatcher.Parse(["/build"]);

        Assert.True(matcher.IsIgnored("build", isDirectory: true));
        Assert.True(matcher.IsIgnored("build/app.exe"));
        Assert.False(matcher.IsIgnored("src/build", isDirectory: true));
        Assert.False(matcher.IsIgnored("src/build/app.exe"));
    }

    [Fact]
    public void DoubleStarMatchesAnyDepth()
    {
        var matcher = GitIgnoreMatcher.Parse(["**/temp/"]);

        Assert.True(matcher.IsIgnored("temp", isDirectory: true));
        Assert.True(matcher.IsIgnored("a/temp", isDirectory: true));
        Assert.True(matcher.IsIgnored("a/b/temp/file.txt"));
        Assert.False(matcher.IsIgnored("template/file.txt"));
    }

    [Fact]
    public void NegatedPatternReincludesFile()
    {
        var matcher = GitIgnoreMatcher.Parse(["*.log", "!keep.log", "!logs/important.log"]);

        Assert.True(matcher.IsIgnored("app.log"));
        Assert.False(matcher.IsIgnored("keep.log"));
        Assert.False(matcher.IsIgnored("dir/keep.log"));
        Assert.False(matcher.IsIgnored("logs/important.log"));
    }

    [Fact]
    public void NegationCannotReincludeFileInsideIgnoredDirectory()
    {
        var matcher = GitIgnoreMatcher.Parse(["build/", "!build/keep.txt"]);

        Assert.True(matcher.IsIgnored("build/keep.txt"));
    }

    [Fact]
    public void SeparatorlessPatternMatchesAnySegment()
    {
        var matcher = GitIgnoreMatcher.Parse(["node_modules"]);

        Assert.True(matcher.IsIgnored("node_modules/app.js"));
        Assert.True(matcher.IsIgnored("packages/node_modules/app.js"));
        Assert.False(matcher.IsIgnored("node_modules_backup/app.js"));
    }

    [Fact]
    public void SupportsQuestionMarkAndCharacterClass()
    {
        var matcher = GitIgnoreMatcher.Parse(["file?.txt", "[ab]?.md"]);

        Assert.True(matcher.IsIgnored("file1.txt"));
        Assert.False(matcher.IsIgnored("file12.txt"));
        Assert.True(matcher.IsIgnored("a1.md"));
        Assert.False(matcher.IsIgnored("c1.md"));
    }

    [Fact]
    public void IgnoresCommentsAndSupportsEscapedMarkers()
    {
        var matcher = GitIgnoreMatcher.Parse(["# comment", string.Empty, "\\#literal", "\\!literal"]);

        Assert.False(matcher.IsIgnored("# comment"));
        Assert.True(matcher.IsIgnored("#literal"));
        Assert.True(matcher.IsIgnored("!literal"));
        Assert.False(matcher.IsIgnored("literal"));
    }

    [Fact]
    public void Load_WithoutGitIgnore_ReturnsEmptyMatcher()
    {
        var directory = Path.Combine(Path.GetTempPath(), "svnmanager-gitignore-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        try
        {
            var matcher = GitIgnoreMatcher.Load(directory);

            Assert.False(matcher.HasRules);
            Assert.False(matcher.IsIgnored("anything.txt"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Load_ReadsGitIgnoreFromWorkingCopyRoot()
    {
        var directory = Path.Combine(Path.GetTempPath(), "svnmanager-gitignore-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        File.WriteAllLines(Path.Combine(directory, ".gitignore"), ["*.tmp", "dist/"]);

        try
        {
            var matcher = GitIgnoreMatcher.Load(directory);

            Assert.True(matcher.HasRules);
            Assert.True(matcher.IsIgnored("cache.tmp"));
            Assert.True(matcher.IsIgnored("dist/app.js"));
            Assert.False(matcher.IsIgnored("src/app.cs"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
