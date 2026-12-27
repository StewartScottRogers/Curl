using System.Text;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// BL-7458: <c>ldap://</c> hands the connector events that take the head of an HTTP proxy's CONNECT reply, with and
/// without StartTLS, as curl 8.24.0's <c>-D</c> holds it.
/// </summary>
[TestClass]
public sealed class Bl7458ConnectReplyHeadTests
{
    [TestMethod]
    [DataRow(TransportSecurityLevel.None, DisplayName = "plain")]
    [DataRow(TransportSecurityLevel.Try, DisplayName = "--ssl")]
    public async Task ExecuteAsync_ThroughATunnel_PassesTheHeadOn(TransportSecurityLevel level)
    {
        HeadCollectingEvents events = new();
        RecordingConnector connector = new(ConnectResult.Connected(new ScriptedConnection()));
        LdapProtocolHandler handler = new(connector, LdapDialect.OpenLdap, new FakeLogonTokenSource(0));

        await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("ldap://127.0.0.1:21900/dc=x"), Output = new MemoryStream(), SslLevel = level, Events = events });
        await IConnectReplyHeadWritingEvents.PassOnAsync(connector.Targets[0].Events, "head"u8.ToArray(), CancellationToken.None);

        CollectionAssert.AreEqual(new[] { "head" }, events.Heads);
    }

    private sealed class HeadCollectingEvents : IConnectReplyHeadWritingEvents
    {
        private readonly NoTransferEvents rest = NoTransferEvents.Instance;

        public List<string> Heads { get; } = [];

        public ValueTask WriteConnectReplyHeadAsync(ReadOnlyMemory<byte> head, CancellationToken cancellationToken)
        {
            Heads.Add(Encoding.Latin1.GetString(head.Span));
            return ValueTask.CompletedTask;
        }

        public void ReportInfo(string text) => rest.ReportInfo(text);

        public void ReportConnectionOpened(ConnectionOpenedEvent opened) => rest.ReportConnectionOpened(opened);

        public void ReportConnectionReused(ConnectionReusedEvent reused) => rest.ReportConnectionReused(reused);

        public void ReportTlsHandshake(TlsHandshakeEvent handshake) => rest.ReportTlsHandshake(handshake);

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent) => rest.ReportTlsData(bytes, sent);

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes) => rest.ReportRequestHeader(bytes);

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes) => rest.ReportResponseHeader(bytes);

        public void ReportDataSent(ReadOnlySpan<byte> bytes) => rest.ReportDataSent(bytes);

        public void ReportDataReceived(ReadOnlySpan<byte> bytes) => rest.ReportDataReceived(bytes);
    }
}
