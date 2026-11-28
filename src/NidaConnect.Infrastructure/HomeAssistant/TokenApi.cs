using System.Net;
using System.Text.Json;
using NidaConnect.Core.HomeAssistant;

namespace NidaConnect.Infrastructure.HomeAssistant;

/// <summary>A token from Home Assistant's /auth/token.</summary>
public sealed record TokenGrant(string AccessToken, string? RefreshToken, TimeSpan ExpiresIn);

/// <summary>Home Assistant's OAuth endpoints (/auth/token, /auth/revoke). Form-encoded, as Home Assistant expects.</summary>
public sealed class TokenApi(HttpClient http)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    public Task<TokenGrant> ExchangeAsync(ServerAddress server, string code, string clientId, string verifier, CancellationToken ct) =>
        PostAsync(server, new()
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["client_id"] = clientId,
            ["code_verifier"] = verifier,
        }, ct);

    public Task<TokenGrant> RefreshAsync(ServerAddress server, string refreshToken, string clientId, CancellationToken ct) =>
        PostAsync(server, new()
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = clientId,
        }, ct);

    /// <summary>Best effort: signing out should not fail because Home Assistant is offline.</summary>
    public async Task RevokeAsync(ServerAddress server, string refreshToken)
    {
        try
        {
            using var timeout = new CancellationTokenSource(Timeout);
            using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = refreshToken });
            using var _ = await http.PostAsync(server.Resolve("auth/revoke"), form, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
        }
    }

    private async Task<TokenGrant> PostAsync(ServerAddress server, Dictionary<string, string> fields, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Timeout);
        try
        {
            using var form = new FormUrlEncodedContent(fields);
            using var response = await http.PostAsync(server.Resolve("auth/token"), form, timeout.Token).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                var status = (int)response.StatusCode;
                throw status is >= 400 and < 500
                    ? new CredentialRejectedException($"Home Assistant answered {status}.")
                    : new HomeAssistantUnreachableException($"Home Assistant answered {status}.");
            }
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false));
            var root = json.RootElement;
            var access = root.TryGetProperty("access_token", out var a) ? a.GetString() : null;
            if (string.IsNullOrEmpty(access))
            {
                throw new HomeAssistantUnreachableException("No access token in the answer.");
            }
            var refresh = root.TryGetProperty("refresh_token", out var r) ? r.GetString() : null;
            var expires = root.TryGetProperty("expires_in", out var e) && e.TryGetDouble(out var seconds) ? seconds : 1800;
            return new TokenGrant(access, refresh, TimeSpan.FromSeconds(expires));
        }
        catch (Exception e) when (e is HttpRequestException or JsonException || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new HomeAssistantUnreachableException("Home Assistant could not be reached.", e);
        }
    }
}
