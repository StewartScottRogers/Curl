using System.Net;
using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// Pins <c>%{response_code}</c> after an <c>AUTH</c> refusal and after <c>--ssl-reqd</c> met a
/// server without <c>STARTTLS</c> (BL-6403, fitness finding STD-297). curl 8.23.0 reports the
/// last reply's code: <c>535</c> for a refused login (exit 67) and the <c>EHLO</c> reply's
/// <c>250</c> for a missing <c>STARTTLS</c> (exit 64).
/// </summary>
[TestClass]
public sealed class SmtpResponseCodeAfterRefusalTests
{
    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ExecuteAsync_AuthRefused_ReportsTheRefusalCodeWithExit67()
    {
        const string Replies = "220 hi ESMTP\r\n250-hi\r\n250 AUTH PLAIN LOGIN\r\n334 VXNlcm5hbWU6\r\n535 5.7.8 Authentication failed\r\n";
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("smtp://127.0.0.1:18025/c"),
            Output = Stream.Null,
            Credentials = new NetworkCredential("test", "wrong"),
        };

        SmtpRun run = await SmtpRun.ExecuteAsync(Diagnostics, context, new ScriptedConnection(Encoding.Latin1.GetBytes(Replies)), new FakeSaslAuthenticator("LOGIN", null, [1]));

        Assert.AreEqual(CurlExitCode.LoginDenied, run.Result.ExitCode);
        Assert.AreEqual(535, run.Result.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_StartTlsRequiredButNotAdvertised_ReportsTheEhloCodeWithExit64()
    {
        const string Replies = "220 hi ESMTP\r\n250-hi\r\n250 AUTH PLAIN LOGIN\r\n";

        SmtpRun run = await SmtpRun.ExecuteAsync(Diagnostics, "smtp://127.0.0.1:18025/c", new ScriptedConnection(Encoding.Latin1.GetBytes(Replies)), TransportSecurityLevel.Required);

        Assert.AreEqual(CurlExitCode.UseSslFailed, run.Result.ExitCode);
        Assert.AreEqual(250, run.Result.Report?.ResponseCode);
    }
}
