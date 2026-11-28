namespace NidaConnect.Core.HomeAssistant;

/// <summary>The state of the Home Assistant connection, shown in the panel.</summary>
public enum ConnectionState
{
    NotConfigured,
    Connecting,
    Connected,

    /// <summary>Home Assistant refused the credential; the user has to sign in again.</summary>
    AuthFailed,

    /// <summary>Connected, but the Nida integration is not there.</summary>
    NidaNotFound,

    /// <summary>No answer; trying again with growing pauses.</summary>
    Unreachable,
}
