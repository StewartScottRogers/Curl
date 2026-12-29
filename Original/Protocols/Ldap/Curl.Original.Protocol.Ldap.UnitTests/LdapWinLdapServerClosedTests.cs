using System.Net;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins what the Windows build prints when the LDAP server closes the connection, against a server that then stops
/// listening (the next connect is refused) and one that goes on listening (the next connect opens), as measured with
/// curl 8.24.0's Windows build (BL-7359).
/// </summary>
[TestClass]
public sealed class LdapWinLdapServerClosedTests
{
    private const string BindSuccess = "30 0c 02 01 01 61 07 0a 01 00 04 00 04 00";

    private const string SearchDone = "30 0c 02 01 02 65 07 0a 01 00 04 00 04 00";

    private const string RebindSuccess = "30 0c 02 01 03 61 07 0a 01 00 04 00 04 00";

    private const string RootDseDone = "30 0c 02 01 01 65 07 0a 01 00 04 00 04 00";

    private const string RefusedBind = "30 0c 02 01 03 61 07 0a 01 31 04 00 04 00";

    [TestMethod]
    [DataRow("ldap://example.test/dc=x")]
    [DataRow("ldaps://example.test/dc=x")]
    public async Task ExecuteAsync_ServerClosesInsteadOfAnsweringTheSimpleBind_FailsWith38Unavailable(string url)
    {
        TransferResult result = await RunAsync(url, true, Opened(), Opened(), Refused());

        Assert.AreEqual(BindFailure("Unavailable"), result);
    }

    [TestMethod]
    [DataRow("ldap://example.test/dc=x", 1)]
    [DataRow("ldaps://example.test/dc=x", 0)]
    public async Task ExecuteAsync_ServerClosesAfterTheSimpleBindAndStopsListening_FailsWith39ServerDown(string url, int idleConnections)
    {
        TransferResult result = await RunAsync(url, true, [.. Idle(idleConnections), Opened(BindSuccess), Refused()]);

        Assert.AreEqual(SearchFailure("Server Down"), result);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerClosesAfterTheSimpleBindAndAgainAfterTheRebind_FailsWith39Unavailable()
    {
        TransferResult result = await RunAsync("ldaps://example.test/dc=x", true, Opened(BindSuccess), Opened(RebindSuccess));

        Assert.AreEqual(SearchFailure("Unavailable"), result);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerClosesAfterTheSimpleBindAndAtTheRebind_FailsWith39Unavailable()
    {
        TransferResult result = await RunAsync("ldaps://example.test/dc=x", true, Opened(BindSuccess), Opened());

        Assert.AreEqual(SearchFailure("Unavailable"), result);
    }

    // curl 8.24.0 (Windows): resultCode 1, 8, 49 and 53, over ldap and ldaps, the connection then closed or left open (BL-7545).
    [TestMethod]
    [DataRow("ldap://example.test/dc=x", 1)]
    [DataRow("ldaps://example.test/dc=x", 0)]
    public async Task ExecuteAsync_ServerClosesAfterTheSimpleBindAndRefusesTheRebind_FailsWith39ServerDown(string url, int idleConnections)
    {
        TransferResult result = await RunAsync(url, true, [.. Idle(idleConnections), Opened(BindSuccess), Opened(RefusedBind)]);

        Assert.AreEqual(SearchFailure("Server Down"), result);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerClosesOnceAfterTheSimpleBind_BindsAndSearchesOnANewConnection()
    {
        TransferResult result = await RunAsync("ldaps://example.test/dc=x", true, Opened(BindSuccess), Opened(RebindSuccess, SearchDone));

        Assert.AreEqual(TransferResult.Success(0), result);
    }

    // curl 8.24.0 (Windows) sent bind 1, search 2, then on the new connection bind 3, search 2, unbind 4 (BL-7423).
    [TestMethod]
    public async Task ExecuteAsync_ServerClosesOnceAfterTheSimpleBind_NumbersTheRebindAsCurlDoes()
    {
        const string RebindSuccess = "30 0c 02 01 03 61 07 0a 01 00 04 00 04 00";
        var second = new ScriptedConnection(Hex.Bytes(RebindSuccess), Hex.Bytes(SearchDone));

        TransferResult result = await RunAsync("ldaps://example.test/dc=x", true, Opened(BindSuccess), ConnectResult.Connected(second));

        Assert.AreEqual(TransferResult.Success(0), result);
        CollectionAssert.AreEqual(new[] { (0x60, 3), (0x63, 2), (0x42, 4) }, OperationsAndMessageIds(second.Sent));
    }

    [TestMethod]
    public async Task ExecuteAsync_LdapsServerClosesAtTheFirstRootDseRead_FailsWith38ServerDown()
    {
        TransferResult result = await RunAsync("ldaps://example.test/dc=x", false, Opened(), Opened(), Refused());

        Assert.AreEqual(BindFailure("Server Down"), result);
    }

    [TestMethod]
    public async Task ExecuteAsync_LdapServerClosesAtTheFirstRootDseReadAndStopsListening_FailsWith38Unavailable()
    {
        TransferResult result = await RunAsync("ldap://example.test/dc=x", false, Opened(), Opened(), Refused());

        Assert.AreEqual(BindFailure("Unavailable"), result);
    }

    [TestMethod]
    public async Task ExecuteAsync_LdapServerClosesAtTheFirstRootDseReadAndGoesOnListening_FailsWith38ServerDown()
    {
        TransferResult result = await RunAsync("ldap://example.test/dc=x", false, Opened(), Opened(), Opened());

        Assert.AreEqual(BindFailure("Server Down"), result);
    }

    [TestMethod]
    public async Task ExecuteAsync_LdapServerClosesAfterAnsweringARootDseReadAndStopsListening_FailsWith38Unavailable()
    {
        TransferResult result = await RunAsync("ldap://example.test/dc=x", false, Opened(), Opened(RootDseDone), Refused());

        Assert.AreEqual(BindFailure("Unavailable"), result);
    }

    [TestMethod]
    public async Task ExecuteAsync_LdapServerClosesAfterAnsweringARootDseReadAndGoesOnListening_FailsWith38ServerDown()
    {
        TransferResult result = await RunAsync("ldap://example.test/dc=x", false, Opened(), Opened(RootDseDone), Opened());

        Assert.AreEqual(BindFailure("Server Down"), result);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerAnswersTheFirstRootDseReadWithBytesThatAreNoMessage_FailsWith38Timeout()
    {
        TransferResult result = await RunAsync("ldap://example.test/dc=x", false, Opened(), Opened("05 00"));

        Assert.AreEqual(BindFailure("Timeout"), result);
    }

    // Each LDAPMessage sent: SEQUENCE, a short or long length, INTEGER messageID, then the operation's tag.
    private static List<(int Operation, int MessageId)> OperationsAndMessageIds(byte[] sent)
    {
        List<(int, int)> messages = [];
        for (int at = 0; at < sent.Length;)
        {
            int header = 2, length = sent[at + 1];
            if ((length & 0x80) != 0)
            {
                header += length & 0x7f;
                length = sent[(at + 2)..(at + header)].Aggregate(0, (total, next) => (total << 8) | next);
            }

            int id = at + header;
            messages.Add((sent[id + 2 + sent[id + 1]], sent[id + 2]));
            at += header + length;
        }

        return messages;
    }

    private static TransferResult BindFailure(string text) =>
        TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind " + text);

    private static TransferResult SearchFailure(string text) =>
        TransferResult.Failure(CurlExitCode.LdapSearchFailed, "LDAP remote: " + text);

    private static ConnectResult Opened(params string[] replies) =>
        ConnectResult.Connected(new ScriptedConnection([.. replies.Select(Hex.Bytes)]));

    private static ConnectResult Refused() => ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused");

    // Curl's own connection over ldap://, which carries no bytes while WinLDAP uses its own.
    private static IEnumerable<ConnectResult> Idle(int count) => Enumerable.Range(0, count).Select(_ => Opened());

    private static async Task<TransferResult> RunAsync(string url, bool withCredentials, params ConnectResult[] connects)
    {
        var connector = new SequenceConnector(connects);
        var handler = new LdapProtocolHandler(connector, LdapDialect.WinLdap, new FakeLogonTokenSource(2));
        var context = new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Credentials = withCredentials ? new NetworkCredential("cn=a", "b") : null,
        };

        return await handler.ExecuteAsync(context);
    }

    private sealed class SequenceConnector(ConnectResult[] results) : IConnector
    {
        private int next;

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            ValueTask.FromResult(results[next++]);
    }
}
