using SvnManager.App.Services;

namespace SvnManager.Tests;

public class FilterRulePatternTests
{
    [Theory]
    [InlineData(@"src\Services\SvnCli.cs", false, "/src/Services/SvnCli.cs")]
    [InlineData("bin", true, "/bin/")]
    [InlineData("/root/file.txt", false, "/root/file.txt")]
    [InlineData(@"D:\repo\file.cs", false, "")]
    [InlineData("..", true, "")]
    [InlineData("../outside.txt", false, "")]
    public void BuildPattern_AnchorsPathToRepositoryRoot(
        string relativePath,
        bool isDirectory,
        string expected) =>
        Assert.Equal(expected, FilterRulePattern.BuildPattern(relativePath, isDirectory));
}
