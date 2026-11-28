namespace NidaConnect.Core.HomeAssistant;

/// <summary>How the app signs in to Home Assistant. Value object; stored encrypted.</summary>
public abstract record HaCredential
{
    private HaCredential()
    {
    }

    /// <summary>Signed in through Home Assistant's login page; the refresh token renews short-lived access tokens.</summary>
    public sealed record OAuth(string RefreshToken, string ClientId) : HaCredential;

    /// <summary>A long-lived access token the user made in their Home Assistant profile.</summary>
    public sealed record LongLived(string Token) : HaCredential;
}

public interface ICredentialStore
{
    HaCredential? Load();

    void Save(HaCredential credential);

    void Delete();
}
