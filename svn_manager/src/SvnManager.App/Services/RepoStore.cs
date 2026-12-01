using SvnManager.App.Models;

namespace SvnManager.App.Services;

public sealed class RepoStore(AppPaths paths)
{
    public List<RepoConfig> Load() => JsonFileStore.Load(paths.RepositoriesFile, () => new List<RepoConfig>());

    public void Save(IEnumerable<RepoConfig> repositories) =>
        JsonFileStore.Save(paths.RepositoriesFile, repositories.ToList());
}
