using System.Net;
using System.Text;
using Curl.Original.Protocol.Pop3.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// Pins what a POP3 session tells the authenticator about GSSAPI's preference, which curl 8.24.0's <c>sasl_choose_krb5</c>
/// reads to choose GSSAPI for a user with a password only when GSSAPI is the one mechanism preferred (BL-6779).
/// </summary>
[TestClass]
public sealed class Pop3ProtocolHandlerGssapiPreferenceTests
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
        var sasl = new ScriptedSaslAuthenticator();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("pop3://127.0.0.1:18110/"),
            Output = Stream.Null,
            Credentials = new NetworkCredential("user@curl.test", "secret"),
            Mail = new MailRequestOptions { LoginOptions = loginOptions },
        };
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes("+OK ready\r\n+OK\r\nSASL GSSAPI PLAIN\r\n.\r\n"));
        Diagnostics.Arrange("login options", loginOptions ?? "none");

        await new Pop3ProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider(), sasl).ExecuteAsync(context);

        string? actual = sasl.Requests.FirstOrDefault()?.RequiredMechanism;
        Diagnostics.Act("required mechanism", actual);
        Diagnostics.Assert("required mechanism", expectedRequiredMechanism, actual);
        Assert.AreEqual(expectedRequiredMechanism, actual);
    }

    [TestMethod]
    [DataRow("AUTH=GSSAPI;AUTH=PLAIN", "*", "GSSAPI,PLAIN", DisplayName = "GSSAPI then PLAIN")]
    [DataRow("AUTH=PLAIN;AUTH=GSSAPI", "*", "GSSAPI,PLAIN", DisplayName = "PLAIN then GSSAPI")]
    [DataRow("auth=plain;AUTH=login;AUTH=plain", "*", "LOGIN,PLAIN", DisplayName = "repeats and any case")]
    [DataRow("AUTH=*;AUTH=PLAIN", "*", "", DisplayName = "AUTH=* then PLAIN is as AUTH=*")]
    [DataRow("AUTH=PLAIN;AUTH=*", "*", "", DisplayName = "PLAIN then AUTH=* is as AUTH=*")]
    [DataRow("AUTH=*;AUTH=EXTERNAL", "*", "CRAM-MD5,DIGEST-MD5,EXTERNAL,GSSAPI,LOGIN,OAUTHBEARER,PLAIN,SCRAM-SHA-1,SCRAM-SHA-256,XOAUTH2", DisplayName = "AUTH=* then EXTERNAL adds it")]
    public async Task ExecuteAsync_SeveralAuthOptions_EveryOneCounts(string loginOptions, string expectedRequiredMechanism, string expectedAllowed)
    {
        var sasl = new ScriptedSaslAuthenticator();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("pop3://127.0.0.1:18110/"),
            Output = Stream.Null,
            Credentials = new NetworkCredential("user@curl.test", "secret"),
            Mail = new MailRequestOptions { LoginOptions = loginOptions },
        };
        Diagnostics.Arrange("login options", loginOptions);

        await new Pop3ProtocolHandler(new QueuedConnector(ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes("+OK ready\r\n+OK\r\nSASL GSSAPI PLAIN\r\n.\r\n")))), new QueuedTlsProvider(), sasl).ExecuteAsync(context);

        SaslRequest request = sasl.Requests.First();
        string actualAllowed = request.AllowedMechanisms is null ? string.Empty : string.Join(",", request.AllowedMechanisms.Order(StringComparer.Ordinal));
        Diagnostics.Act("required mechanism and allowed", request.RequiredMechanism + " " + actualAllowed);
        Diagnostics.Assert("required mechanism", expectedRequiredMechanism, request.RequiredMechanism);
        Assert.AreEqual(expectedRequiredMechanism, request.RequiredMechanism);
        Diagnostics.Assert("allowed mechanisms", expectedAllowed, actualAllowed);
        Assert.AreEqual(expectedAllowed, actualAllowed);
    }
}
