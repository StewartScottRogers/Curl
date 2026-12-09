using System.Net;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins fitness finding STD-373: with <c>-I</c> the OpenLDAP dialect reports <c>LDAP local: &lt;url&gt;</c>, sends no search
/// and exits 0 even when the search would have failed (curl 8.18 and 8.23.0).
/// </summary>
[TestClass]
public sealed class FitnessStd373Tests
{
    private const string BindSuccess = "30 0c 02 01 01 61 07 0a 01 00 04 00 04 00";

    private const string SearchNoSuchObject = "30 0c 02 01 02 65 07 0a 01 20 04 00 04 00";

    private const string Url = "ldap://127.0.0.1:38901/ou=nonexist,dc=example,dc=org??base";

    [TestMethod]
    public async Task ExecuteAsync_OpenLdapNoBodyOnMissingBase_ExitsOkReportsLocalUrlAndSendsNoSearch()
    {
        (TransferResult noBody, int noBodySent, RecordingTransferEvents events) = await RunAsync(noBody: true);
        (TransferResult searched, int searchedSent, _) = await RunAsync(noBody: false);

        Assert.AreEqual(CurlExitCode.Ok, noBody.ExitCode);
        CollectionAssert.Contains(events.Lines, "LDAP local: " + Url);
        Assert.AreNotEqual(CurlExitCode.Ok, searched.ExitCode);
        Assert.IsLessThan(searchedSent, noBodySent);
    }

    private static async Task<(TransferResult Result, int SentLength, RecordingTransferEvents Events)> RunAsync(bool noBody)
    {
        var connection = new ScriptedConnection([Hex.Bytes(BindSuccess), Hex.Bytes(SearchNoSuchObject)]);
        var handler = new LdapProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection)), LdapDialect.OpenLdap);
        var events = new RecordingTransferEvents();
        var context = new TransferContext
        {
            Url = CurlUrl.Parse(Url),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("cn=admin", "admin"),
            NoBody = noBody,
            Events = events,
        };

        TransferResult result = await handler.ExecuteAsync(context);
        return (result, connection.Sent.Length, events);
    }
}
