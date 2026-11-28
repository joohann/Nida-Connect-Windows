using NidaConnect.Core.HomeAssistant;

namespace NidaConnect.Infrastructure.HomeAssistant;

/// <summary>
/// Access tokens for one Home Assistant, whichever address it is reached on. OAuth access tokens live about
/// 30 minutes, so they are renewed with the refresh token shortly before they expire.
/// </summary>
public sealed class HomeAssistantAuth(HaCredential credential, TokenApi api, Func<DateTimeOffset> clock,
    (string Token, DateTimeOffset Expires)? seed = null) : IAccessTokenProvider
{
    private (string Token, DateTimeOffset Expires)? _cached = seed;

    public bool CanRefresh => credential is HaCredential.OAuth;

    public async Task<string> AccessTokenAsync(bool forceRefresh, ServerAddress server, CancellationToken cancellationToken)
    {
        switch (credential)
        {
            case HaCredential.LongLived longLived:
                return longLived.Token;
            case HaCredential.OAuth oauth:
                if (!forceRefresh && _cached is { } cached && cached.Expires > clock() + TimeSpan.FromMinutes(1))
                {
                    return cached.Token;
                }
                var grant = await api.RefreshAsync(server, oauth.RefreshToken, oauth.ClientId, cancellationToken).ConfigureAwait(true);
                _cached = (grant.AccessToken, clock() + grant.ExpiresIn);
                return grant.AccessToken;
            default:
                throw new CredentialRejectedException("Unknown credential.");
        }
    }
}
