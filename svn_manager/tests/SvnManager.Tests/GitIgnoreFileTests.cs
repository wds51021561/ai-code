using System.IO;
using SvnManager.App.Services;

namespace SvnManager.Tests;

public class GitIgnoreFileTests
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
        Assert.Equal(expected, GitIgnoreFile.BuildPattern(relativePath, isDirectory));

    [Fact]
    public void AddPatterns_CreatesFileAndSkipsDuplicates()
    {
        var directory = Path.Combine(Path.GetTempPath(), "svnmanager-gitignore-file-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        try
        {
            var added = GitIgnoreFile.AddPatterns(directory, ["/app.log", "/bin/", "/app.log"]);

            Assert.Equal(2, added);
            Assert.Equal(["/app.log", "/bin/"], File.ReadAllLines(GitIgnoreFile.GetPath(directory)));

            Assert.Equal(0, GitIgnoreFile.AddPatterns(directory, ["/app.log", "/bin/"]));
            Assert.Equal(["/app.log", "/bin/"], File.ReadAllLines(GitIgnoreFile.GetPath(directory)));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void AddPatterns_AppendsAfterContentWithoutTrailingNewline()
    {
        var directory = Path.Combine(Path.GetTempPath(), "svnmanager-gitignore-file-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        File.WriteAllText(GitIgnoreFile.GetPath(directory), "/old.log");

        try
        {
            var added = GitIgnoreFile.AddPatterns(directory, ["/new.log"]);

            Assert.Equal(1, added);
            Assert.Equal(["/old.log", "/new.log"], File.ReadAllLines(GitIgnoreFile.GetPath(directory)));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
