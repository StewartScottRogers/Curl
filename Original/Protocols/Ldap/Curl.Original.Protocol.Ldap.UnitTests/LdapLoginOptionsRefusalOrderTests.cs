using System.Net;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins when the OpenLDAP build refuses malformed <c>--login-options</c>: after it connects, as curl 8.24.0 (Linux) does
/// (measured 2026-12-26, BL-7358).
/// </summary>
[TestClass]
public sealed class LdapLoginOptionsRefusalOrderTests
{
    [TestMethod]
    public async Task ExecuteAsync_MalformedLoginOptions_ConnectsThenClosesWith49()
    {
        var connection = new ScriptedConnection([]);
        var connector = new RecordingConnector(ConnectResult.Connected(connection));

        (TransferResult result, IEnumerable<string> lines) = await RunAsync(connector);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.SetoptOptionSyntax, "Malformed option provided in a setopt"), result);
        Assert.HasCount(1, connector.Targets);
        Assert.IsEmpty(connection.Sent);
        CollectionAssert.AreEqual(new[] { "closing connection #0" }, lines.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_MalformedLoginOptionsAndRefusedConnection_FailsWith7()
    {
        var connector = new RecordingConnector(ConnectResult.Failed(CurlExitCode.CouldntConnect, "Failed to connect"));

        (TransferResult result, IEnumerable<string> lines) = await RunAsync(connector);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        CollectionAssert.AreEqual(new[] { "closing connection #0" }, lines.ToArray());
    }

    private static async Task<(TransferResult Result, IEnumerable<string> Lines)> RunAsync(RecordingConnector connector)
    {
        var events = new RecordingTransferEvents();
        var handler = new LdapProtocolHandler(connector, LdapDialect.OpenLdap, new FakeLogonTokenSource(2));
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("ldap://127.0.0.1:18389/x"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("a", "b"),
            Mail = new MailRequestOptions { LoginOptions = "zz" },
            Events = events,
        };

        return (await handler.ExecuteAsync(context), events.Lines);
    }
}
