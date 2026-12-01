using System.IO;
using SvnManager.App.Models;
using SvnManager.App.ViewModels;

namespace SvnManager.Tests;

public class StatusTreeNodeViewModelTests
{
    [Fact]
    public void Build_GroupsByDirectory_AndSortsDirectoriesBeforeFiles()
    {
        var entries = new[]
        {
            CreateEntry(@"src\Services\SvnCli.cs"),
            CreateEntry("README.md"),
            CreateEntry(@"src\App.cs"),
        };

        var nodes = StatusTreeNodeViewModel.Build(entries);

        Assert.Equal(2, nodes.Count);
        Assert.Equal("src", nodes[0].Name);
        Assert.True(nodes[0].IsDirectory);
        Assert.Equal("README.md", nodes[1].Name);

        var src = nodes[0];
        Assert.Equal(2, src.Children.Count);
        Assert.Equal("Services", src.Children[0].Name);
        Assert.Equal("App.cs", src.Children[1].Name);
        Assert.Equal(@"src\Services", src.Children[0].RelativePath);
        Assert.Equal("2 项", src.StatusText);
    }

    [Fact]
    public void CheckingDirectory_SelectsAllDescendantEntries()
    {
        var entries = new[]
        {
            CreateEntry(@"src\App.cs"),
            CreateEntry(@"src\Services\SvnCli.cs"),
            CreateEntry(@"docs\README.md"),
        };
        var nodes = StatusTreeNodeViewModel.Build(entries);
        var src = Assert.Single(nodes, node => node.Name == "src");

        src.IsChecked = true;

        Assert.True(entries[0].IsSelected);
        Assert.True(entries[1].IsSelected);
        Assert.False(entries[2].IsSelected);
        Assert.True(src.IsChecked);
    }

    [Fact]
    public void CheckingFiles_UpdatesDirectoryTriState()
    {
        var entries = new[]
        {
            CreateEntry(@"src\App.cs"),
            CreateEntry(@"src\Program.cs"),
        };
        var nodes = StatusTreeNodeViewModel.Build(entries);
        var src = Assert.Single(nodes);
        Assert.False(src.IsChecked);

        entries[0].IsSelected = true;
        Assert.Null(src.IsChecked);

        entries[1].IsSelected = true;
        Assert.True(src.IsChecked);

        src.IsChecked = false;
        Assert.False(entries[0].IsSelected);
        Assert.False(entries[1].IsSelected);
        Assert.False(src.IsChecked);
    }

    [Fact]
    public void Build_CompactsSingleChildDirectoryChains()
    {
        var entries = new[]
        {
            CreateEntry(@"src\main\java\com\example\App.java"),
            CreateEntry(@"src\main\java\com\example\Util.java"),
            CreateEntry(@"src\main\resources\app.xml"),
            CreateEntry(@"docs\README.md"),
        };

        var nodes = StatusTreeNodeViewModel.Build(entries);

        var src = Assert.Single(nodes, node => node.Name.StartsWith("src", StringComparison.Ordinal));
        Assert.Equal(@"src\main", src.Name);
        Assert.Equal(@"src\main", src.RelativePath);
        Assert.Equal(2, src.Children.Count);

        var java = src.Children[0];
        Assert.Equal(@"java\com\example", java.Name);
        Assert.Equal(2, java.Children.Count);
        Assert.All(java.Children, child => Assert.False(child.IsDirectory));

        var resources = src.Children[1];
        Assert.Equal("resources", resources.Name);
        Assert.True(Assert.Single(resources.Children).Entry is not null);

        src.IsChecked = true;
        Assert.True(entries[0].IsSelected);
        Assert.True(entries[1].IsSelected);
        Assert.True(entries[2].IsSelected);
        Assert.False(entries[3].IsSelected);
    }

    [Fact]
    public void BuildGroup_CreatesNamedRootForTrackedAndUntrackedGroups()
    {
        var entries = new[] { CreateEntry(@"src\main\java\App.java") };

        var tracked = StatusTreeNodeViewModel.BuildGroup("已追踪文件", entries);
        var untracked = StatusTreeNodeViewModel.BuildGroup("未追踪文件", []);

        Assert.True(tracked.IsGroup);
        Assert.Equal("已追踪文件", tracked.Name);
        Assert.Single(tracked.Children);
        Assert.Equal(@"src\main\java", tracked.Children[0].Name);
        Assert.Equal(1, tracked.FileCount);

        Assert.True(untracked.IsGroup);
        Assert.Equal("未追踪文件", untracked.Name);
        Assert.Empty(untracked.Children);
        Assert.Equal(0, untracked.FileCount);

        tracked.IsChecked = true;
        Assert.True(entries[0].IsSelected);
    }

    private static StatusEntryViewModel CreateEntry(string relativePath) => new(new SvnStatusEntry
    {
        Path = Path.Combine(@"C:\repo", relativePath),
        RelativePath = relativePath,
        ItemStatus = SvnStatusKind.Modified,
    });
}
