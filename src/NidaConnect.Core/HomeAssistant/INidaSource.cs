namespace NidaConnect.Core.HomeAssistant;

/// <summary>Live source of Nida data. The services only talk to this interface.</summary>
public interface INidaSource
{
    event Action<NidaEvent>? Changed;

    /// <summary>Connects to the first address that answers, in this order, and keeps reconnecting.</summary>
    void Connect(IReadOnlyList<ServerAddress> routes, IAccessTokenProvider auth);

    /// <summary>New addresses for the next (re)connect, without dropping a working connection.</summary>
    void UpdateRoutes(IReadOnlyList<ServerAddress> routes);

    void Disconnect();

    /// <summary>Re-reads Nida's settings; they change without a state event.</summary>
    void RefreshSettings();
}

/// <summary>Hands out a valid access token for the WebSocket.</summary>
public interface IAccessTokenProvider
{
    /// <summary>True when a rejected token can be retried with a fresh one.</summary>
    bool CanRefresh { get; }

    /// <exception cref="CredentialRejectedException">Home Assistant refused the credential.</exception>
    Task<string> AccessTokenAsync(bool forceRefresh, ServerAddress server, CancellationToken cancellationToken);
}

/// <summary>Home Assistant refused the credential: revoked, expired or wrong.</summary>
public sealed class CredentialRejectedException : Exception
{
    public CredentialRejectedException()
    {
    }

    public CredentialRejectedException(string message)
        : base(message)
    {
    }

    public CredentialRejectedException(string message, Exception inner)
        : base(message, inner)
    {
    }
}

/// <summary>A token request could not reach Home Assistant; worth trying again later.</summary>
public sealed class HomeAssistantUnreachableException : Exception
{
    public HomeAssistantUnreachableException()
    {
    }

    public HomeAssistantUnreachableException(string message)
        : base(message)
    {
    }

    public HomeAssistantUnreachableException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
