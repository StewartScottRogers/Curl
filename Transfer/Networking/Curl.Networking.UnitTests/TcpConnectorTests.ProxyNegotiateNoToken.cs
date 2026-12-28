using System.Net;
using System.Text;
using Curl.Authentication;
using Curl.Networking.Fakes;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <content>
/// Pins curl 8.24.0's line order for a CONNECT whose Negotiate context makes no token (BL-7103, measured on Linux):
/// the failure's line follows "CONNECT: no ALPN negotiated", and follows the 407's Proxy-Authenticate line.
/// </content>
public sealed partial class TcpConnectorTests
{
    private const string NoTokenLine = "gss_acquire_cred() failed: no cache. ";

    [TestMethod]
    public async Task ConnectAsync_WithProxyNegotiateThatMakesNoToken_WritesTheContextsLineWhereCurlDoes()
    {
        var (result, events) = await ConnectWithNoNegotiateTokenAsync();

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("CONNECT tunnel failed, response 407", result.ErrorMessage);
        var noAlpn = events.Transcript.IndexOf("* CONNECT: no ALPN negotiated");
        Assert.AreEqual("* " + NoTokenLine, events.Transcript[noAlpn + 1]);
        Assert.AreEqual("* Proxy auth using Negotiate with user 'u'", events.Transcript[noAlpn + 2]);
        var header = events.Transcript.IndexOf("< Proxy-Authenticate: Negotiate");
        Assert.AreEqual("* " + NoTokenLine, events.Transcript[header + 1]);
        Assert.AreEqual("< Content-Length: 5", events.Transcript[header + 2]);
        Assert.IsFalse(events.Info.Any(line => line.StartsWith("Ignore ", StringComparison.Ordinal)));
    }

    private async Task<(ConnectResult Result, RecordingTransferEvents Events)> ConnectWithNoNegotiateTokenAsync()
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(
            "HTTP/1.1 407 Auth\r\nProxy-Authenticate: Negotiate\r\nContent-Length: 5\r\n\r\nhello"));
        var options = HttpProxyTunnelOptions.Default with { ProxyAuthSchemes = HttpAuthSchemes.Negotiate, ProxyAuthenticator = new NoTokenAuthenticator() };
        var connector = new TcpConnector(new FakeDnsResolver(IPAddress.Loopback), new FakeTcpDialer { DialOutcome = _ => connection }, new FakeTlsProvider(), new ManualTimeProvider(), options);
        var events = new RecordingTransferEvents();

        var result = await connector.ConnectAsync(AuthenticatingTarget with { Events = events }, CancellationToken.None);

        return (result, events);
    }

    private sealed class NoTokenAuthenticator : IHttpAuthenticator
    {
        public string? CreateAuthorization(HttpAuthRequest request, IReadOnlyList<string> challenges)
        {
            request.Events!.ReportInfo(NoTokenLine);
            return null;
        }
    }
}