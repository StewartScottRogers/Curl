using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// BL-7458: the head of an HTTP proxy's CONNECT reply reaches the transfer's header output for the control and for
/// the data connection, as curl 8.24.0's <c>-D</c> holds both.
/// </summary>
[TestClass]
public sealed class Bl7458ConnectReplyHeadTests
{
    [TestMethod]
    public async Task ExecuteAsync_ThroughATunnel_PassesTheHeadsOfBothConnectionsOn()
    {
        HeadCollectingEvents events = new();
        TunnelConnector connector = new(
            ScriptedConnection.FromReplies(
                "220 ready\r\n331 Password required\r\n230 Logged in\r\n257 \"/\" is current directory\r\n"
                + "229 Entering Extended Passive Mode (|||21106|)\r\n200 Type set\r\n213 5\r\n150 Opening\r\n226 Transfer complete\r\n"),
            new ScriptedConnection("hello"u8.ToArray()));
        TransferContext context = new() { Url = CurlUrl.Parse("ftp://127.0.0.1:2121/a.txt"), Output = new MemoryStream(), Events = events };

        TransferResult result = await new FtpProtocolHandler(connector).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(new[] { "head 1", "head 2" }, events.Heads);
    }

    /// <summary>Writes a numbered head to each target's events before it answers, as the connector does for a CONNECT reply.</summary>
    private sealed class TunnelConnector(params ScriptedConnection[] connections) : IConnector
    {
        private int connects;

        public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            ScriptedConnection connection = connections[connects++];
            await IConnectReplyHeadWritingEvents.PassOnAsync(target.Events, Encoding.Latin1.GetBytes($"head {connects}"), cancellationToken);
            return ConnectResult.Connected(connection);
        }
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
