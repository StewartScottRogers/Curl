using System.Net;
using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// Pins what an SMTP session tells the authenticator about GSSAPI's preference, which curl 8.24.0's <c>sasl_choose_krb5</c>
/// reads to choose GSSAPI for a user with a password only when GSSAPI is the one mechanism preferred (BL-6779).
/// </summary>
[TestClass]
public sealed class SmtpProtocolHandlerGssapiPreferenceTests
{
    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(null, null, DisplayName = "no login options")]
    [DataRow("AUTH=*", "*", DisplayName = "AUTH=*")]
    [DataRow("AUTH=PLAIN", "PLAIN", DisplayName = "PLAIN alone")]
    [DataRow("AUTH=GSSAPI", "GSSAPI", DisplayName = "GSSAPI alone")]
    public async Task ExecuteAsync_LoginOptions_RequireGssapiOnlyWhenItIsTheOnePreferred(string? loginOptions, string? expectedRequiredMechanism)
    {
        var sasl = new FakeSaslAuthenticator(null, null);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("smtp://127.0.0.1:18025/"),
            Output = Stream.Null,
            Credentials = new NetworkCredential("user@curl.test", "secret"),
            Mail = new MailRequestOptions { LoginOptions = loginOptions },
        };
        Diagnostics.Arrange("login options", loginOptions ?? "none");

        await SmtpRun.ExecuteAsync(
            Diagnostics,
            context,
            new ScriptedConnection(Encoding.Latin1.GetBytes("220 localhost ESMTP\r\n250-localhost\r\n250 AUTH GSSAPI PLAIN\r\n221 Bye\r\n")),
            sasl);

        string? actual = sasl.Choices.FirstOrDefault().Request?.RequiredMechanism;
        Diagnostics.Act("required mechanism", actual);
        Diagnostics.Assert("required mechanism", expectedRequiredMechanism, actual);
        Assert.AreEqual(expectedRequiredMechanism, actual);
    }
}
