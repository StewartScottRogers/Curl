using System.Net;
using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// Pins what an IMAP session tells the authenticator about GSSAPI's preference, which curl 8.24.0's
/// <c>sasl_choose_krb5</c> reads to choose GSSAPI for a user with a password only when GSSAPI is the one
/// mechanism preferred (<c>prefmech == SASL_MECH_GSSAPI</c>; upstream tests 5033 to 5037, BL-6743).
/// </summary>
[TestClass]
public sealed class ImapProtocolHandlerGssapiPreferenceTests
{
    private const string Url = "imap://127.0.0.1:18143/";

    /// <summary>Gets or sets the running test's context, which carries its diagnostics.</summary>
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(null, null, DisplayName = "no login options")]
    [DataRow("AUTH=*", "*", DisplayName = "AUTH=*")]
    [DataRow("AUTH=GSSAPI;AUTH=PLAIN", "*", DisplayName = "GSSAPI beside PLAIN")]
    [DataRow("AUTH=PLAIN", "*", DisplayName = "PLAIN alone")]
    [DataRow("AUTH=GSSAPI", "GSSAPI", DisplayName = "GSSAPI alone")]
    [DataRow("auth=gssapi", "GSSAPI", DisplayName = "GSSAPI alone in lower case")]
    public async Task ExecuteAsync_LoginOptions_RequireGssapiOnlyWhenItIsTheOnePreferred(string? loginOptions, string? expectedRequiredMechanism)
    {
        var authenticator = new RequestCapturingSaslAuthenticator();
        Diagnostics.Arrange("loginOptions", DiagnosticText.Escape(loginOptions));

        await ImapRun.ExecuteAsync(
            new TransferContext
            {
                Url = CurlUrl.Parse(Url),
                Output = Stream.Null,
                Credentials = new NetworkCredential("user@curl.test", "secret"),
                Mail = new MailRequestOptions { LoginOptions = loginOptions },
            },
            new ScriptedConnection(Encoding.Latin1.GetBytes("* OK ready\r\n* CAPABILITY IMAP4rev1 AUTH=GSSAPI AUTH=PLAIN\r\nA001 OK done\r\n")),
            authenticator);

        Diagnostics.Act("required mechanism", authenticator.Request?.RequiredMechanism);
        Diagnostics.Assert("required mechanism", expectedRequiredMechanism, authenticator.Request?.RequiredMechanism);
        Assert.AreEqual(expectedRequiredMechanism, authenticator.Request?.RequiredMechanism);
    }

    private sealed class RequestCapturingSaslAuthenticator : ISaslAuthenticator
    {
        public SaslRequest? Request { get; private set; }

        public string? ChooseMechanism(SaslRequest request, IReadOnlyList<string> offeredMechanisms)
        {
            Request = request;
            return null;
        }

        public ISaslExchange Begin(string mechanism, SaslRequest request) => throw new InvalidOperationException("No mechanism is chosen.");
    }
}
