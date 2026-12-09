using System.IO;
using SvnManager.App.Models;
using SvnManager.App.Services;

namespace SvnManager.Tests;

public sealed class FilterRuleStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "svnmanager-filter-store-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void SaveAndLoad_RoundTripsGlobalRules()
    {
        var store = new FilterRuleStore(new AppPaths(_root));
        store.Save(new FilterRuleConfig
        {
            FilterRules = ["*.log", "bin/"],
            ExclusionRules = ["logs/keep.log"],
        });

        var loaded = store.Load();

        Assert.Equal(["*.log", "bin/"], loaded.FilterRules);
        Assert.Equal(["logs/keep.log"], loaded.ExclusionRules);
    }

    [Fact]
    public void RepoStore_RoundTripsProjectRules()
    {
        var store = new RepoStore(new AppPaths(_root));
        store.Save([
            new RepoConfig
            {
                Name = "demo",
                WorkingCopyPath = Path.Combine(_root, "wc"),
                Filter = new FilterRuleConfig
                {
                    FilterRules = ["generated/"],
                    ExclusionRules = ["generated/api.cs"],
                },
            },
        ]);

        var loaded = Assert.Single(store.Load());

        Assert.Equal(["generated/"], loaded.Filter.FilterRules);
        Assert.Equal(["generated/api.cs"], loaded.Filter.ExclusionRules);
    }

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
