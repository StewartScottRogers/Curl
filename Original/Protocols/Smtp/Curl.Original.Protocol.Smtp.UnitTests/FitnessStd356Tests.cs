using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// STD-356: a session whose greeting is refused, or whose STARTTLS handshake fails, reports the
/// last SMTP reply's code as curl's <c>%{response_code}</c> does (curl 8.23.0: 554 and 220).
/// </summary>
[TestClass]
public sealed class FitnessStd356Tests
{
    private static async Task<TransferResult> RunAsync(string serverBytes, QueuedTlsProvider tls, TransportSecurityLevel level)
    {
        var connection = new SmtpProtocolHandlerTwoUrlTests.PoolingConnection(SmtpProtocolHandlerTwoUrlTests.Read(serverBytes));
        var handler = new SmtpProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection, null)), tls);
        return StampedTimings.Without(await handler.ExecuteAsync(
            new TransferContext
            {
                Url = CurlUrl.Parse("smtp://127.0.0.1:18356/mail.txt"),
                Output = Stream.Null,
                Upload = new MemoryStream("x\r\n"u8.ToArray()),
                Mail = new MailRequestOptions { From = "a@x", Recipients = ["b@x"] },
                SslLevel = level,
            }));
    }

    [TestMethod]
    public async Task ExecuteAsync_GreetingRefused_ReportsTheGreetingCode()
    {
        TransferResult result = await RunAsync("554 no service\r\n", new QueuedTlsProvider(), TransportSecurityLevel.None);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(554, result.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_StartTlsHandshakeFails_ReportsTheStartTlsReplyCode()
    {
        var tls = new QueuedTlsProvider(ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "untrusted"));

        TransferResult result = await RunAsync(
            "220 mock\r\n250-mock\r\n250-STARTTLS\r\n250 AUTH PLAIN LOGIN\r\n220 go ahead\r\n", tls, TransportSecurityLevel.Required);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.AreEqual(220, result.Report?.ResponseCode);
    }
}
