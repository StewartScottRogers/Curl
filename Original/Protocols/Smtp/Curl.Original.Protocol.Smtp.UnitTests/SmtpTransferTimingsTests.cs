using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// Pins STD-271 for SMTP: <c>%{time_pretransfer}</c> is taken when the greeting, <c>EHLO</c>,
/// <c>STARTTLS</c> and authentication have finished, not right after the TCP connect, and
/// <c>%{time_appconnect}</c> is the end of the <c>STARTTLS</c> handshake.
/// </summary>
[TestClass]
public sealed class SmtpTransferTimingsTests
{
    [TestMethod]
    public async Task ExecuteAsync_PlainGreeting_StampsPreTransferAfterTheGreetingNotAfterTheConnect()
    {
        var connection = new ScriptedConnection(Bytes("220 localhost ESMTP\r\n", "250-localhost\r\n250 OK\r\n", SmtpRun.HelpReply, "221 Bye\r\n"));
        var connector = new QueuedConnector(ConnectResult.Connected(connection, new ConnectTimings(0, 0, 0, null)));

        TransferResult result = await new SmtpProtocolHandler(connector, new QueuedTlsProvider()).ExecuteAsync(Context(TransportSecurityLevel.None));

        TransferTimings timings = result.Report!.Timings!;
        Assert.IsNull(timings.Connect!.TlsHandshakeCompleted);
        // The connector returned one step after the start and the connect phase ended one step after that (the clock steps 1000 per read).
        Assert.AreEqual(timings.Started + 2000, timings.RequestReady);
        Assert.AreEqual(timings.RequestReady, timings.RequestSent);
        Assert.IsGreaterThan(timings.RequestReady!.Value, timings.FirstByteReceived!.Value);
    }

    [TestMethod]
    public async Task ExecuteAsync_StartTlsThenGreetAgain_StampsAppConnectAtTheHandshakeAndPreTransferAfterIt()
    {
        var plaintext = new ScriptedConnection(Bytes("220 localhost ESMTP\r\n", "250-localhost\r\n250 STARTTLS\r\n", "220 Ready to start TLS\r\n"));
        var secured = new ScriptedConnection(Bytes("250-localhost\r\n250 OK\r\n", SmtpRun.HelpReply, "221 Bye\r\n"));
        var connector = new QueuedConnector(ConnectResult.Connected(plaintext, new ConnectTimings(0, 0, 0, null)));

        TransferResult result = await new SmtpProtocolHandler(connector, new QueuedTlsProvider(ConnectResult.Connected(secured))).ExecuteAsync(Context(TransportSecurityLevel.Required));

        TransferTimings timings = result.Report!.Timings!;
        long appConnect = timings.Connect!.TlsHandshakeCompleted!.Value;
        Assert.IsGreaterThan(timings.Connect.Connected!.Value, appConnect);
        Assert.IsGreaterThan(appConnect, timings.RequestReady!.Value);
    }

    private static TransferContext Context(TransportSecurityLevel level) =>
        new()
        {
            Url = CurlUrl.Parse("smtp://127.0.0.1:18025/x"),
            Output = Stream.Null,
            SslLevel = level,
            TimeProvider = new SteppingTimeProvider(1000),
        };

    private static byte[][] Bytes(params string[] reads) => [.. reads.Select(Encoding.Latin1.GetBytes)];
}
