using System.Net;
using System.Text;
using Curl.Original.Protocol.Pop3.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// Pins STD-271 for POP3: <c>%{time_pretransfer}</c> is taken when the greeting, <c>CAPA</c>,
/// <c>STLS</c> and login have finished, not right after the TCP connect, and
/// <c>%{time_appconnect}</c> is the end of the <c>STLS</c> handshake.
/// </summary>
[TestClass]
public sealed class Pop3TransferTimingsTests
{
    [TestMethod]
    public async Task ExecuteAsync_PlainLogin_StampsPreTransferAfterTheLoginNotAfterTheConnect()
    {
        var connection = new ScriptedConnection(Bytes(
            "+OK hi\r\n", "+OK Capability list follows\r\nUSER\r\n.\r\n", "+OK\r\n", "+OK logged in\r\n", "+OK 2 messages\r\n1 52\r\n.\r\n", "+OK Bye\r\n"));
        var connector = new QueuedConnector(ConnectResult.Connected(connection, new ConnectTimings(0, 0, 0, null)));

        TransferResult result = await new Pop3ProtocolHandler(connector, new QueuedTlsProvider()).ExecuteAsync(Context(TransportSecurityLevel.None));

        TransferTimings timings = result.Report!.Timings!;
        Assert.IsNull(timings.Connect!.TlsHandshakeCompleted);
        // The connector returned one step after the start and the login ended one step after that (the clock steps 1000 per read).
        Assert.AreEqual(timings.Started + 2000, timings.RequestReady);
        Assert.AreEqual(timings.RequestReady, timings.RequestSent);
        Assert.IsGreaterThan(timings.RequestReady!.Value, timings.FirstByteReceived!.Value);
    }

    [TestMethod]
    public async Task ExecuteAsync_StlsThenLogin_StampsAppConnectAtTheHandshakeAndPreTransferAfterTheLogin()
    {
        var plaintext = new ScriptedConnection(Bytes("+OK hi\r\n", "+OK Capability list follows\r\nUSER\r\nSTLS\r\n.\r\n", "+OK go\r\n"));
        var secured = new ScriptedConnection(Bytes(
            "+OK Capability list follows\r\nUSER\r\n.\r\n", "+OK\r\n", "+OK logged in\r\n", "+OK 2 messages\r\n1 52\r\n.\r\n", "+OK Bye\r\n"));
        var connector = new QueuedConnector(ConnectResult.Connected(plaintext, new ConnectTimings(0, 0, 0, null)));

        TransferResult result = await new Pop3ProtocolHandler(connector, new QueuedTlsProvider(ConnectResult.Connected(secured))).ExecuteAsync(Context(TransportSecurityLevel.Required));

        TransferTimings timings = result.Report!.Timings!;
        long appConnect = timings.Connect!.TlsHandshakeCompleted!.Value;
        Assert.IsGreaterThan(timings.Connect.Connected!.Value, appConnect);
        Assert.IsGreaterThan(appConnect, timings.RequestReady!.Value);
    }

    private static TransferContext Context(TransportSecurityLevel level) =>
        new()
        {
            Url = CurlUrl.Parse("pop3://127.0.0.1:18110/"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("user", "secret"),
            SslLevel = level,
            TimeProvider = new SteppingTimeProvider(1000),
        };

    private static byte[][] Bytes(params string[] reads) => [.. reads.Select(Encoding.Latin1.GetBytes)];
}
