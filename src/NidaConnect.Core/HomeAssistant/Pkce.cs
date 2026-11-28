using System.Security.Cryptography;
using System.Text;

namespace NidaConnect.Core.HomeAssistant;

/// <summary>PKCE for the browser sign-in (RFC 7636): a random verifier and its S256 challenge.</summary>
public static class Pkce
{
    /// <summary>32 random bytes, base64url: used for the state and the verifier.</summary>
    public static string RandomToken() => Base64Url(RandomNumberGenerator.GetBytes(32));

    public static string Challenge(string verifier) => Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
}
