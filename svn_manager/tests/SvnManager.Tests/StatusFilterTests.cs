using SvnManager.App.Services;

namespace SvnManager.Tests;

public class StatusFilterTests
{
    [Fact]
    public void Matches_WithoutFilters_ReturnsTrue()
    {
        Assert.True(StatusFilter.Matches(@"src\Services\SvnCli.cs", null, null));
        Assert.True(StatusFilter.Matches(@"src\Services\SvnCli.cs", "  ", "  "));
    }

    [Fact]
    public void MatchesKeyword_IsCaseInsensitiveAndAcceptsForwardSlashes()
    {
        Assert.True(StatusFilter.MatchesKeyword(@"src\Services\SvnCli.cs", "svncli"));
        Assert.True(StatusFilter.MatchesKeyword(@"src\Services\SvnCli.cs", "src/services"));
        Assert.False(StatusFilter.MatchesKeyword(@"src\Services\SvnCli.cs", "models"));
    }

    [Fact]
    public void MatchesKeyword_MultipleTokensMustAllMatch()
    {
        Assert.True(StatusFilter.MatchesKeyword(@"src\Services\SvnCli.cs", "services cs"));
        Assert.True(StatusFilter.MatchesKeyword(@"src\Services\SvnCli.cs", "services;cs"));
        Assert.False(StatusFilter.MatchesKeyword(@"src\Services\SvnCli.cs", "services xaml"));
    }

    [Fact]
    public void Matches_ExtensionFilter_AcceptsCommaSpaceAndWildcardTokens()
    {
        Assert.True(StatusFilter.Matches(@"src\App.xaml", null, "cs, xaml"));
        Assert.True(StatusFilter.Matches(@"src\App.xaml", null, "*.XAML;*.cs"));
        Assert.True(StatusFilter.Matches(@"db\schema.sql", null, ".SQL"));
        Assert.False(StatusFilter.Matches(@"docs\README.md", null, "cs xaml sql"));
    }

    [Fact]
    public void Matches_ExtensionFilter_SupportsExtensionlessFiles()
    {
        Assert.True(StatusFilter.Matches(@"docs\README", null, "noext"));
        Assert.True(StatusFilter.Matches(@"docs\README", null, "无扩展名"));
        Assert.False(StatusFilter.Matches(@"docs\README.md", null, "noext"));
    }

    [Fact]
    public void Matches_KeywordAndExtension_MustBothMatch()
    {
        Assert.True(StatusFilter.Matches(@"src\Services\SvnCli.cs", "services", "cs"));
        Assert.False(StatusFilter.Matches(@"src\Services\SvnCli.cs", "services", "xaml"));
        Assert.False(StatusFilter.Matches(@"src\Services\SvnCli.cs", "viewmodels", "cs"));
    }

    [Fact]
    public void IsGitIgnoreFile_DetectsGitIgnoreAtAnyLevel()
    {
        Assert.True(StatusFilter.IsGitIgnoreFile(".gitignore"));
        Assert.True(StatusFilter.IsGitIgnoreFile(@"src\.gitignore"));
        Assert.True(StatusFilter.IsGitIgnoreFile("src/.GITIGNORE"));
        Assert.False(StatusFilter.IsGitIgnoreFile("src/.gitignore.bak"));
        Assert.False(StatusFilter.IsGitIgnoreFile("src/my.gitignore"));
    }

    [Fact]
    public void ParseExtensions_EmptyOrWildcard_ReturnsNoConstraint()
    {
        Assert.Empty(StatusFilter.ParseExtensions(null));
        Assert.Empty(StatusFilter.ParseExtensions("   "));
        Assert.Empty(StatusFilter.ParseExtensions("*"));
    }

    [Theory]
    [InlineData("cs", ".cs")]
    [InlineData(".CS", ".cs")]
    [InlineData("*.sql", ".sql")]
    [InlineData(" xaml ", ".xaml")]
    [InlineData("noext", "")]
    [InlineData("无扩展名", "")]
    public void NormalizeExtension_NormalizesCommonForms(string token, string expected) =>
        Assert.Equal(expected, StatusFilter.NormalizeExtension(token));
}
