namespace NidaConnect.Core.HomeAssistant;

/// <summary>A finished browser sign-in: the credential to keep, and the first access token to connect with.</summary>
public sealed record SignInResult(HaCredential Credential, string AccessToken, DateTimeOffset Expires);

public enum SignInError
{
    Rejected,
    TimedOut,
    Denied,
    Unreachable,
    Cancelled,
}

public sealed class SignInException(SignInError error, string? message = null, Exception? inner = null)
    : Exception(message ?? error.ToString(), inner)
{
    public SignInError Error { get; } = error;
}

/// <summary>Signs in through Home Assistant's own login page in the browser.</summary>
public interface ISignInFlow
{
    /// <exception cref="SignInException">The sign-in did not finish.</exception>
    Task<SignInResult> RunAsync(ServerAddress server, Action<Uri> openBrowser, CancellationToken cancellationToken);
}
