using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SvnManager.App.Models;

namespace SvnManager.App.Services;

public sealed class CredentialStore(AppPaths paths)
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("SvnManager.Credentials.v1");

    private readonly object _gate = new();

    public SvnCredentials? Get(string repositoryId)
    {
        lock (_gate)
        {
            var map = LoadMap();
            if (!map.TryGetValue(repositoryId, out var encoded) || string.IsNullOrWhiteSpace(encoded))
            {
                return null;
            }

            try
            {
                var protectedBytes = Convert.FromBase64String(encoded);
                var plainBytes = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser);
                var payload = JsonSerializer.Deserialize<StoredCredential>(Encoding.UTF8.GetString(plainBytes));
                return payload is null
                    ? null
                    : new SvnCredentials(payload.Username, payload.Password);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    public void Save(string repositoryId, SvnCredentials credentials)
    {
        lock (_gate)
        {
            var map = LoadMap();
            var payload = new StoredCredential(credentials.Username, credentials.Password);
            var plainBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));
            var protectedBytes = ProtectedData.Protect(plainBytes, Entropy, DataProtectionScope.CurrentUser);
            map[repositoryId] = Convert.ToBase64String(protectedBytes);
            SaveMap(map);
        }
    }

    public void Remove(string repositoryId)
    {
        lock (_gate)
        {
            var map = LoadMap();
            if (map.Remove(repositoryId))
            {
                SaveMap(map);
            }
        }
    }

    private Dictionary<string, string> LoadMap() =>
        JsonFileStore.Load(paths.CredentialsFile, () => new Dictionary<string, string>());

    private void SaveMap(Dictionary<string, string> map) =>
        JsonFileStore.Save(paths.CredentialsFile, map);

    private sealed record StoredCredential(string Username, string Password);
}
