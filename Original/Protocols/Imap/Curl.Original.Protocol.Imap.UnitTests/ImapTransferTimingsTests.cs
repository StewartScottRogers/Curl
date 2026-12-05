using System.Net;
using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// Pins STD-271 for IMAP: <c>%{time_pretransfer}</c> is taken when the greeting, <c>CAPABILITY</c>,
/// <c>STARTTLS</c> and login have finished, not right after the TCP connect, and
/// <c>%{time_appconnect}</c> is the end of the <c>STARTTLS</c> handshake.
/// </summary>
[TestClass]
public sealed class ImapTransferTimingsTests
{
    private const string ListReply = "* LIST () \"/\" INBOX\r\nA004 OK LIST completed\r\n";

    private const string LogoutReply = "* BYE Logging out\r\nA005 OK LOGOUT completed\r\n";

    [TestMethod]
    public async Task ExecuteAsync_PlainLogin_StampsPreTransferAfterTheLoginNotAfterTheConnect()
    {
        var connection = new ScriptedConnection(Bytes(
            "* OK ready\r\n", "* CAPABILITY IMAP4rev1\r\nA001 OK done\r\n", "A002 OK LOGIN completed\r\n", "* LIST () \"/\" INBOX\r\nA003 OK LIST completed\r\n", "* BYE Logging out\r\nA004 OK LOGOUT completed\r\n"));
        var connector = new QueuedConnector(ConnectResult.Connected(connection, new ConnectTimings(0, 0, 0, null)));

        TransferResult result = await new ImapProtocolHandler(connector, new QueuedTlsProvider()).ExecuteAsync(Context(TransportSecurityLevel.None));

        TransferTimings timings = result.Report!.Timings!;
        Assert.IsNull(timings.Connect!.TlsHandshakeCompleted);
        // The connector returned one step after the start and the login ended one step after that (the clock steps 1000 per read); before STD-271 this was the first.
        Assert.AreEqual(timings.Started + 2000, timings.RequestReady);
        Assert.AreEqual(timings.RequestReady, timings.RequestSent);
        Assert.IsGreaterThan(timings.RequestReady!.Value, timings.FirstByteReceived!.Value);
    }

    [TestMethod]
    public async Task ExecuteAsync_StartTlsThenLogin_StampsAppConnectAtTheHandshakeAndPreTransferAfterTheLogin()
    {
        var plaintext = new ScriptedConnection(Bytes(
            "* OK ready\r\n", "* CAPABILITY IMAP4rev1 STARTTLS\r\nA001 OK done\r\n", "A002 OK Begin TLS negotiation now\r\n"));
        var secured = new ScriptedConnection(Bytes(
            "* CAPABILITY IMAP4rev1\r\nA003 OK done\r\n", "A004 OK LOGIN completed\r\n", ListReply, LogoutReply));
        var connector = new QueuedConnector(ConnectResult.Connected(plaintext, new ConnectTimings(0, 0, 0, null)));

        TransferResult result = await new ImapProtocolHandler(connector, new QueuedTlsProvider(ConnectResult.Connected(secured))).ExecuteAsync(Context(TransportSecurityLevel.Required));

        TransferTimings timings = result.Report!.Timings!;
        long appConnect = timings.Connect!.TlsHandshakeCompleted!.Value;
        Assert.IsGreaterThan(timings.Connect.Connected!.Value, appConnect);
        Assert.IsGreaterThan(appConnect, timings.RequestReady!.Value);
        Assert.IsGreaterThan(timings.RequestReady.Value - 1, timings.RequestSent!.Value);
    }

    private static TransferContext Context(TransportSecurityLevel level) =>
        new()
        {
            Url = CurlUrl.Parse("imap://127.0.0.1:18143/"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("user", "secret"),
            SslLevel = level,
            TimeProvider = new SteppingTimeProvider(1000),
        };

    private static byte[][] Bytes(params string[] reads) => [.. reads.Select(Encoding.Latin1.GetBytes)];
}
