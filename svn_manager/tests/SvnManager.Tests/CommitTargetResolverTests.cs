using SvnManager.App.Services;

namespace SvnManager.Tests;

public class CommitTargetResolverTests
{
    private const string Root = @"D:\wc";

    [Fact]
    public void IncludesAddedAncestorDirectories()
    {
        var targets = new[] { @"D:\wc\a\b\file.txt" };
        var addedDirectories = new[] { @"D:\wc\a", @"D:\wc\a\b", @"D:\wc\other" };

        var result = CommitTargetResolver.IncludeAddedParentDirectories(targets, addedDirectories, Root);

        Assert.Equal(3, result.Count);
        Assert.Contains(@"D:\wc\a\b\file.txt", result);
        Assert.Contains(@"D:\wc\a\b", result);
        Assert.Contains(@"D:\wc\a", result);
        Assert.DoesNotContain(@"D:\wc\other", result);
    }

    [Fact]
    public void DeduplicatesTargetsAndAncestorsIgnoringCase()
    {
        var targets = new[] { @"D:\wc\a\file.txt", @"d:\WC\A\file.txt" };
        var addedDirectories = new[] { @"D:\wc\a" };

        var result = CommitTargetResolver.IncludeAddedParentDirectories(targets, addedDirectories, Root);

        Assert.Equal(2, result.Count);
        Assert.Contains(@"D:\wc\a\file.txt", result);
        Assert.Contains(@"D:\wc\a", result);
    }

    [Fact]
    public void LeavesTargetsUnchangedWhenNoDirectoryWasAdded()
    {
        var targets = new[] { @"D:\wc\a\file.txt" };

        var result = CommitTargetResolver.IncludeAddedParentDirectories(targets, [], Root);

        Assert.Equal(targets, result);
    }

    [Fact]
    public void StopsAtWorkingCopyRoot()
    {
        var targets = new[] { @"D:\wc\file.txt" };
        var addedDirectories = new[] { @"D:\wc", @"D:\" };

        var result = CommitTargetResolver.IncludeAddedParentDirectories(targets, addedDirectories, Root);

        var only = Assert.Single(result);
        Assert.Equal(@"D:\wc\file.txt", only);
    }
}
