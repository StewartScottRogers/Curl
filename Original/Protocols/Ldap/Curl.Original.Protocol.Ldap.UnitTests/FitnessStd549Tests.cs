using System.Net;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// STD-549 (BL-7041, ADR-1998): the <c>-v</c> lines around the StartTLS handshake, measured with curl 8.24.0 (OpenLDAP dialect)
/// against a loopback server: the connect is reported again once the session is on TLS, and a refused certificate is named once.
/// </summary>
[TestClass]
public sealed class FitnessStd549Tests
{
    private const string StartTlsSuccess = "300c02010178070a010004000400";

    private const string SearchSuccess = "300c02010265070a010004000400";

    private static readonly ConnectionOpenedEvent Opened = new()
    {
        HostName = "127.0.0.1",
        RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, 389),
        LocalEndPoint = new IPEndPoint(IPAddress.Loopback, 50000),
        ConnectionNumber = 0,
    };

    [TestMethod]
    [DataRow(TransportSecurityLevel.Required, true, 2, DisplayName = "after a handshake")]
    [DataRow(TransportSecurityLevel.Required, false, 1, DisplayName = "not after a failed one")]
    [DataRow(TransportSecurityLevel.None, true, 1, DisplayName = "not without StartTLS")]
    public async Task ExecuteAsync_StartTls_ReportsTheConnectAgainOnceTheSessionIsOnTls(TransportSecurityLevel level, bool handshakeSucceeds, int expected)
    {
        var events = new OpenedCountingEvents();
        ConnectResult handshake = handshakeSucceeds
            ? ConnectResult.Connected(new ScriptedConnection(Hex.Bytes(SearchSuccess)))
            : ConnectResult.Failed(CurlExitCode.SslConnectError, "TLS connect error: alert");

        await RunAsync(level, handshake, events, new ReportingConnector(new ScriptedConnection(Hex.Bytes(StartTlsSuccess)), Opened));

        CollectionAssert.AreEqual(Enumerable.Repeat(Opened, expected).ToArray(), events.Opened);
    }

    [TestMethod]
    public async Task ExecuteAsync_StartTlsOnAConnectThatReportedNone_ReportsNone()
    {
        var events = new OpenedCountingEvents();

        TransferResult result = await RunAsync(
            TransportSecurityLevel.Required,
            ConnectResult.Connected(new ScriptedConnection(Hex.Bytes(SearchSuccess))),
            events,
            new RecordingConnector(ConnectResult.Connected(new ScriptedConnection(Hex.Bytes(StartTlsSuccess)))));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsEmpty(events.Opened);
    }

    [TestMethod]
    [DataRow(true, 0, DisplayName = "the handshake reported it")]
    [DataRow(false, 1, DisplayName = "the handshake did not")]
    public async Task ExecuteAsync_HandshakeFails_ReportsItsMessageUnlessTheHandshakeDid(bool isEchoed, int expected)
    {
        const string Message = "SSL certificate problem: self-signed certificate";
        var events = new RecordingTransferEvents();
        ConnectResult handshake = ConnectResult.Failed(CurlExitCode.PeerFailedVerification, Message);

        TransferResult result = await RunAsync(
            TransportSecurityLevel.Required,
            isEchoed ? handshake.WithErrorMessageEchoed() : handshake,
            events,
            new RecordingConnector(ConnectResult.Connected(new ScriptedConnection(Hex.Bytes(StartTlsSuccess)))));

        Assert.AreEqual(CurlExitCode.UseSslFailed, result.ExitCode);
        Assert.AreEqual(isEchoed, result.IsErrorMessageEchoed);
        Assert.HasCount(expected, events.Lines.Where(line => line == Message));
    }

    private static async Task<TransferResult> RunAsync(TransportSecurityLevel level, ConnectResult handshake, ITransferEvents events, IConnector connector)
    {
        var handler = new LdapProtocolHandler(connector, LdapDialect.OpenLdap, new FakeLogonTokenSource(0), new AnsweringTlsProvider(handshake));
        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("ldap://127.0.0.1/dc=x"),
            Output = new MemoryStream(),
            SslLevel = level,
            Events = events,
        });
    }

    private sealed class AnsweringTlsProvider(ConnectResult result) : ITlsProvider
    {
        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
            ValueTask.FromResult(result);
    }

    private sealed class ReportingConnector(IConnection connection, ConnectionOpenedEvent opened) : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            target.Events.ReportConnectionOpened(opened);
            return ValueTask.FromResult(ConnectResult.Connected(connection));
        }
    }

    private sealed class OpenedCountingEvents : ITransferEvents
    {
        public List<ConnectionOpenedEvent> Opened { get; } = [];

        public void ReportConnectionOpened(ConnectionOpenedEvent opened) => Opened.Add(opened);

        public void ReportInfo(string text)
        {
        }

        public void ReportConnectionReused(ConnectionReusedEvent reused)
        {
        }

        public void ReportTlsHandshake(TlsHandshakeEvent handshake)
        {
        }

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent)
        {
        }

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataSent(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataReceived(ReadOnlySpan<byte> bytes)
        {
        }
    }
}
