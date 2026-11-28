using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NidaConnect.Core.HomeAssistant;

namespace NidaConnect.App.HomeAssistant;

/// <summary>
/// Keeps the Home Assistant credential encrypted with Windows DPAPI for the current user: only this Windows
/// account on this PC can read it back. The file holds nothing readable.
/// </summary>
internal sealed class DpapiCredentialStore(string path, string appId) : ICredentialStore
{
    private byte[] Entropy => Encoding.UTF8.GetBytes(appId);

    public HaCredential? Load()
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }
            var json = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path), Entropy, DataProtectionScope.CurrentUser));
            var node = JsonNode.Parse(json);
            return (string?)node?["kind"] switch
            {
                "oauth" when (string?)node["refreshToken"] is { } refresh && (string?)node["clientId"] is { } client =>
                    new HaCredential.OAuth(refresh, client),
                "token" when (string?)node["token"] is { } token => new HaCredential.LongLived(token),
                _ => null,
            };
        }
        catch (Exception e) when (e is CryptographicException or JsonException or IOException)
        {
            return null;
        }
    }

    public void Save(HaCredential credential)
    {
        var node = credential switch
        {
            HaCredential.OAuth o => new JsonObject { ["kind"] = "oauth", ["refreshToken"] = o.RefreshToken, ["clientId"] = o.ClientId },
            HaCredential.LongLived t => new JsonObject { ["kind"] = "token", ["token"] = t.Token },
            _ => throw new ArgumentOutOfRangeException(nameof(credential)),
        };
        var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(node.ToJsonString()), Entropy, DataProtectionScope.CurrentUser);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
    }

    public void Delete()
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
