using SvnManager.App.Services;

namespace SvnManager.Tests;

public class SvnCommandBuilderTests
{
    private const string Wc = @"D:\code\work copy";

    [Fact]
    public void Status_Local_DoesNotUseRemoteFlag()
    {
        var args = SvnCommandBuilder.Status(Wc, checkRemote: false);

        Assert.Equal(["status", "--xml", Wc], args);
    }

    [Fact]
    public void Status_Remote_AddsUpdateFlag()
    {
        var args = SvnCommandBuilder.Status(Wc, checkRemote: true);

        Assert.Equal(["status", "--xml", "-u", Wc], args);
    }

    [Fact]
    public void Update_WithoutRevision_UsesPostpone()
    {
        var args = SvnCommandBuilder.Update(Wc);

        Assert.Equal(["update", "--accept", "postpone", Wc], args);
    }

    [Fact]
    public void Update_WithRevision_AppendsRevisionOption()
    {
        var args = SvnCommandBuilder.Update(Wc, 42);

        Assert.Equal(["update", "--accept", "postpone", "-r", "42", Wc], args);
    }

    [Fact]
    public void Commit_UsesTargetsAndMessageFile()
    {
        var args = SvnCommandBuilder.Commit("targets.txt", "message.txt");

        Assert.Equal(["commit", "--encoding", "UTF-8", "--targets", "targets.txt", "-F", "message.txt"], args);
    }

    [Fact]
    public void Revert_UsesTargetsFile()
    {
        var args = SvnCommandBuilder.Revert("targets.txt");

        Assert.Equal(["revert", "--targets", "targets.txt"], args);
    }

    [Fact]
    public void Add_UsesParentsWithTargetsFile()
    {
        var args = SvnCommandBuilder.Add("targets.txt");

        Assert.Equal(["add", "--parents", "--targets", "targets.txt"], args);
    }

    [Fact]
    public void Add_UsesParentsWithInlineTargets()
    {
        var args = SvnCommandBuilder.Add([@"D:\wc\a.txt"]);

        Assert.Equal(["add", "--parents", @"D:\wc\a.txt"], args);
    }

    [Fact]
    public void Resolve_DefaultsToWorkingAccept()
    {
        var args = SvnCommandBuilder.Resolve(@"D:\wc\a.txt");

        Assert.Equal(["resolve", "--accept", "working", @"D:\wc\a.txt"], args);
    }

    [Fact]
    public void Cleanup_WithRemovalFlags()
    {
        var args = SvnCommandBuilder.Cleanup(Wc, removeUnversioned: true, removeIgnored: true);

        Assert.Equal(["cleanup", "--remove-unversioned", "--remove-ignored", Wc], args);
    }

    [Fact]
    public void Log_WithoutRevisionRange_QueriesHeadBackToOne()
    {
        var args = SvnCommandBuilder.Log(Wc, 100);

        Assert.Equal(["log", "--xml", "-v", "-l", "100", "-r", "HEAD:1", Wc], args);
    }

    [Fact]
    public void Log_WithRevisionRange_BuildsRangeString()
    {
        var args = SvnCommandBuilder.Log(Wc, 50, 10, 20);

        Assert.Equal(["log", "--xml", "-v", "-l", "50", "-r", "10:20", Wc], args);
    }

    [Fact]
    public void Log_WithOnlyStart_DefaultsEndToHead()
    {
        var args = SvnCommandBuilder.Log(Wc, 50, 10, null);

        Assert.Equal(["log", "--xml", "-v", "-l", "50", "-r", "10:HEAD", Wc], args);
    }

    [Fact]
    public void Cat_UsesRevision()
    {
        var args = SvnCommandBuilder.Cat(@"D:\wc\a.txt", "BASE");

        Assert.Equal(["cat", "-r", "BASE", @"D:\wc\a.txt"], args);
    }

    [Fact]
    public void Info_UsesXml()
    {
        var args = SvnCommandBuilder.Info(Wc);

        Assert.Equal(["info", "--xml", Wc], args);
    }
}
