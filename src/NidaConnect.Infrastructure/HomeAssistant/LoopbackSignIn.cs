using System.Net;
using System.Net.Sockets;
using System.Text;
using NidaConnect.Core.HomeAssistant;

namespace NidaConnect.Infrastructure.HomeAssistant;

/// <summary>
/// Signs in through Home Assistant's own login page in the browser (OAuth 2 with PKCE, RFC 8252). A one-shot
/// listener on 127.0.0.1 receives the redirect; Home Assistant accepts it because the client id and the redirect
/// share the same loopback host and port. A plain socket is used, so no administrator rights are needed.
/// </summary>
public sealed class LoopbackSignIn(TokenApi api, int preferredPort, Func<bool, string> page, TimeSpan timeout) : ISignInFlow
{
    public async Task<SignInResult> RunAsync(ServerAddress server, Action<Uri> openBrowser, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(server);
        ArgumentNullException.ThrowIfNull(openBrowser);
        using var listener = Listen();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var clientId = $"http://127.0.0.1:{port}/";
        var redirect = $"http://127.0.0.1:{port}/callback";
        var state = Pkce.RandomToken();
        var verifier = Pkce.RandomToken();

        var query = string.Join('&', new Dictionary<string, string>
        {
            ["response_type"] = "code",
            ["client_id"] = clientId,
            ["redirect_uri"] = redirect,
            ["state"] = state,
            ["code_challenge"] = Pkce.Challenge(verifier),
            ["code_challenge_method"] = "S256",
        }.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value)}"));
        openBrowser(new Uri(server.Resolve("auth/authorize") + "?" + query));

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        var callback = await WaitForCallbackAsync(listener, deadline.Token, cancellationToken).ConfigureAwait(true);
        if (callback.State != state)
        {
            throw new SignInException(SignInError.Rejected, "The answer did not belong to this sign-in.");
        }
        try
        {
            var grant = await api.ExchangeAsync(server, callback.Value, clientId, verifier, cancellationToken).ConfigureAwait(true);
            if (grant.RefreshToken is not { } refresh)
            {
                throw new SignInException(SignInError.Rejected, "No refresh token in the answer.");
            }
            return new SignInResult(new HaCredential.OAuth(refresh, clientId), grant.AccessToken, DateTimeOffset.Now + grant.ExpiresIn);
        }
        catch (CredentialRejectedException e)
        {
            throw new SignInException(SignInError.Rejected, e.Message, e);
        }
        catch (HomeAssistantUnreachableException e)
        {
            throw new SignInException(SignInError.Unreachable, e.Message, e);
        }
    }

    /// <summary>Listens on 127.0.0.1 only; the preferred port keeps the client id stable, any free port otherwise.</summary>
    private TcpListener Listen()
    {
        foreach (var port in new[] { preferredPort, 0 })
        {
            var listener = new TcpListener(IPAddress.Loopback, port);
            try
            {
                listener.Start();
                return listener;
            }
            catch (SocketException)
            {
                listener.Dispose();
            }
        }
        throw new SignInException(SignInError.Unreachable, "No local port for the sign-in.");
    }

    /// <summary>Answers browser requests until the callback arrives: a page for the callback, a 404 for anything else.</summary>
    private async Task<CallbackRequest.Code> WaitForCallbackAsync(TcpListener listener, CancellationToken deadline, CancellationToken cancelled)
    {
        while (true)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(deadline).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                throw new SignInException(cancelled.IsCancellationRequested ? SignInError.Cancelled : SignInError.TimedOut);
            }
            using (client)
            {
                var stream = client.GetStream();
                var buffer = new byte[16 * 1024];
                var read = await stream.ReadAsync(buffer, deadline).ConfigureAwait(true);
                var request = CallbackRequest.Parse(Encoding.UTF8.GetString(buffer, 0, read));
                var (status, body) = request switch
                {
                    CallbackRequest.Code => ("200 OK", page(true)),
                    CallbackRequest.Denied => ("200 OK", page(false)),
                    _ => ("404 Not Found", string.Empty),
                };
                var bytes = Encoding.UTF8.GetBytes(body);
                var head = $"HTTP/1.1 {status}\r\nContent-Type: text/html; charset=utf-8\r\n"
                    + "Content-Security-Policy: default-src 'none'; style-src 'unsafe-inline'\r\n"
                    + $"Cache-Control: no-store\r\nConnection: close\r\nContent-Length: {bytes.Length}\r\n\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(head), deadline).ConfigureAwait(true);
                await stream.WriteAsync(bytes, deadline).ConfigureAwait(true);
                switch (request)
                {
                    case CallbackRequest.Code code:
                        return code;
                    case CallbackRequest.Denied:
                        throw new SignInException(SignInError.Denied);
                }
            }
        }
    }
}
