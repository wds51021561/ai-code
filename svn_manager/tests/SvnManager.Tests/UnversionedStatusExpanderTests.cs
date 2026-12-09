using System.IO;
using SvnManager.App.Models;
using SvnManager.App.Services;

namespace SvnManager.Tests;

public sealed class UnversionedStatusExpanderTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "svnmanager-expand-" + Guid.NewGuid().ToString("N"));

    public UnversionedStatusExpanderTests()
    {
        Directory.CreateDirectory(_root);
    }

    [Fact]
    public void Expand_UnversionedDirectory_ReturnsContainedFiles()
    {
        var directory = Path.Combine(_root, "src", "rpa");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "A.java"), string.Empty);
        File.WriteAllText(Path.Combine(directory, "B.java"), string.Empty);

        var result = UnversionedStatusExpander.Expand(
            [Unversioned(directory, "src/rpa")],
            _root,
            FilterRuleMatcher.Empty);

        Assert.Equal(2, result.Count);
        Assert.All(result, entry =>
        {
            Assert.Equal(SvnStatusKind.Unversioned, entry.ItemStatus);
            Assert.Equal(SvnStatusKind.None, entry.PropsStatus);
        });
        Assert.Contains(result, entry => entry.RelativePath == Path.Combine("src", "rpa", "A.java"));
        Assert.Contains(result, entry => entry.RelativePath == Path.Combine("src", "rpa", "B.java"));
    }

    [Fact]
    public void Expand_SkipsGitIgnoredDirectoriesAndVcsMetadata()
    {
        File.WriteAllLines(Path.Combine(_root, ".gitignore"), ["target/"]);
        var rpa = Path.Combine(_root, "src", "rpa");
        Directory.CreateDirectory(rpa);
        File.WriteAllText(Path.Combine(rpa, "A.java"), string.Empty);

        var target = Path.Combine(_root, "target");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "ignored.txt"), string.Empty);

        var git = Path.Combine(rpa, ".git");
        Directory.CreateDirectory(git);
        File.WriteAllText(Path.Combine(git, "config"), string.Empty);

        var result = UnversionedStatusExpander.Expand(
            [Unversioned(rpa, "src/rpa"), Unversioned(target, "target")],
            _root,
            CreateGitIgnoreMatcher());

        var only = Assert.Single(result);
        Assert.Equal(Path.Combine("src", "rpa", "A.java"), only.RelativePath);
    }

    [Fact]
    public void Expand_IgnoredUnversionedDirectory_ProducesNothing()
    {
        File.WriteAllLines(Path.Combine(_root, ".gitignore"), ["generated/"]);
        var directory = Path.Combine(_root, "generated");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "A.java"), string.Empty);

        var result = UnversionedStatusExpander.Expand(
            [Unversioned(directory, "generated")],
            _root,
            CreateGitIgnoreMatcher());

        Assert.Empty(result);
    }

    [Fact]
    public void Expand_ExclusionRuleReincludesFileInsideGitIgnoredDirectory()
    {
        File.WriteAllLines(Path.Combine(_root, ".gitignore"), ["generated/"]);
        var generated = Path.Combine(_root, "generated");
        Directory.CreateDirectory(generated);
        File.WriteAllText(Path.Combine(generated, "keep.cs"), string.Empty);
        File.WriteAllText(Path.Combine(generated, "drop.cs"), string.Empty);

        var matcher = FilterRuleMatcher.Create(
            _root,
            new FilterRuleConfig(),
            new FilterRuleConfig { ExclusionRules = ["generated/keep.cs"] });

        var result = UnversionedStatusExpander.Expand(
            [Unversioned(generated, "generated")],
            _root,
            matcher);

        var only = Assert.Single(result);
        Assert.Equal(Path.Combine("generated", "keep.cs"), only.RelativePath);
    }

    [Fact]
    public void Expand_PreservesVersionedEntries()
    {
        var file = Path.Combine(_root, "a.txt");
        File.WriteAllText(file, "a");
        var status = new SvnStatusEntry
        {
            Path = file,
            RelativePath = "a.txt",
            ItemStatus = SvnStatusKind.Modified,
        };

        var result = UnversionedStatusExpander.Expand([status], _root, FilterRuleMatcher.Empty);

        Assert.Same(status, Assert.Single(result));
    }

    private FilterRuleMatcher CreateGitIgnoreMatcher() =>
        FilterRuleMatcher.Create(_root, new FilterRuleConfig(), new FilterRuleConfig());

    private static SvnStatusEntry Unversioned(string path, string relativePath) => new()
    {
        Path = path,
        RelativePath = relativePath,
        ItemStatus = SvnStatusKind.Unversioned,
    };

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
