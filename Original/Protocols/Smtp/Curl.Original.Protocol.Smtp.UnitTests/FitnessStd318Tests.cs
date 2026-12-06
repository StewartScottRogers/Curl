using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// STD-318: a session that fails on the reply to <c>STARTTLS</c> reports that reply's code as
/// curl's <c>%{response_code}</c> does (curl 8.23.0: 454 when denied, 220 when more bytes follow it).
/// </summary>
[TestClass]
public sealed class FitnessStd318Tests
{
    private const string GreetingAndEhlo = "220 mock\r\n250-mock\r\n250-STARTTLS\r\n250 AUTH PLAIN LOGIN\r\n";

    [TestMethod]
    [DataRow("454 TLS not available\r\n", CurlExitCode.UseSslFailed, "STARTTLS denied, code 454", 454, DisplayName = "STARTTLS refused with 454")]
    [DataRow("220 go ahead\r\n250-injected\r\n250 AUTH PLAIN\r\n", CurlExitCode.WeirdServerReply, "Weird server reply", 220, DisplayName = "STARTTLS answered 220 with data injected behind it")]
    public async Task ExecuteAsync_StartTlsFailsUnderSslReqd_ReportsTheStartTlsReplyCode(string startTlsReply, CurlExitCode exitCode, string message, int responseCode)
    {
        var connection = new SmtpProtocolHandlerTwoUrlTests.PoolingConnection(
            SmtpProtocolHandlerTwoUrlTests.Read(GreetingAndEhlo), SmtpProtocolHandlerTwoUrlTests.Read(startTlsReply));
        var handler = new SmtpProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection, null)), new QueuedTlsProvider());

        TransferResult result = StampedTimings.Without(await handler.ExecuteAsync(
            new TransferContext
            {
                Url = CurlUrl.Parse("smtp://127.0.0.1:18118/mail.txt"),
                Output = Stream.Null,
                Upload = new MemoryStream("x\r\n"u8.ToArray()),
                Mail = new MailRequestOptions { From = "a@x", Recipients = ["b@x"] },
                SslLevel = TransportSecurityLevel.Required,
            }));

        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        Assert.AreEqual(responseCode, result.Report?.ResponseCode);
    }
}
