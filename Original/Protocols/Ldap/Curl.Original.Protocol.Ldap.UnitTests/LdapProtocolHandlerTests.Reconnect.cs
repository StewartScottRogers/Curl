using System.Net;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins how the Windows build carries a bind over a reconnect and how long it waits on a silent server, as measured with
/// curl 8.24.0's Windows build against a loopback server (2026-12-26, BL-7409).
/// </summary>
public sealed partial class LdapProtocolHandlerTests
{
    private const string PlainUrl = "ldap://127.0.0.1:18389/dc=example";

    private const string TlsUrl = "ldaps://127.0.0.1:18636/dc=example";

    private const string TimedOutBind = "LDAP local: bind via ldap_win_bind Timeout";

    private static readonly TimeSpan BindWait = TimeSpan.FromSeconds(30);

    [TestMethod]
    public async Task ExecuteAsync_LdapServerClosesAtTheSimpleBind_BindsAndSearchesOnANewConnection()
    {
        var clock = new FiringTimeProvider();
        var replacement = Server(clock, Hex.Bytes(BindReply(2, 0)), Hex.Bytes(Done(3)));

        TransferResult result = await RunOnAsync(PlainUrl, clock, Server(clock), replacement);

        Assert.AreEqual(TransferResult.Success(0), result);
        Assert.IsNotEmpty(replacement.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_LdapServerClosesAtTheSimpleBindAndAgainOnTheNewConnection_FailsWith38Unavailable()
    {
        var clock = new FiringTimeProvider();

        TransferResult result = await RunOnAsync(PlainUrl, clock, Server(clock), Server(clock));

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind Unavailable"), result);
    }

    [TestMethod]
    public async Task ExecuteAsync_LdapServerSilentOnTheNewConnection_WaitsThirtySecondsUnbindsAndFailsWithTimeout()
    {
        var clock = new FiringTimeProvider();
        var replacement = Server(clock, new byte[]?[] { null });

        TransferResult result = await RunOnAsync(PlainUrl, clock, Server(clock), replacement);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, TimedOutBind), result);
        CollectionAssert.AreEqual(new[] { BindWait, BindWait }, clock.Waits.ToArray());
        Assert.AreEqual((byte)0x42, replacement.Sent[^2]);
    }

    [TestMethod]
    public async Task ExecuteAsync_LdapServerSilentAtBothBinds_WaitsThirtySecondsForEachAndFailsWithTimeout()
    {
        var clock = new FiringTimeProvider();
        var server = Server(clock, null, null);

        TransferResult result = await RunOnAsync(PlainUrl, clock, server);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, TimedOutBind), result);
        CollectionAssert.AreEqual(new[] { BindWait, BindWait }, clock.Waits.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_LdapsServerSilentAtTheBind_WaitsThirtySecondsOnceAndFailsWithTimeout()
    {
        var clock = new FiringTimeProvider();

        TransferResult result = await RunOnAsync(TlsUrl, clock, Server(clock, new byte[]?[] { null }));

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, TimedOutBind), result);
        CollectionAssert.AreEqual(new[] { BindWait }, clock.Waits.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerSilentAtTheRebindForTheSearch_WaitsThirtySecondsAndFailsWithServerDown()
    {
        var clock = new FiringTimeProvider();

        TransferResult result = await RunOnAsync(TlsUrl, clock, Server(clock, Hex.Bytes(BindReply(1, 0))), Server(clock, new byte[]?[] { null }));

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapSearchFailed, "LDAP remote: Server Down"), result);
        Assert.AreEqual(BindWait, clock.Waits[^1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelledWhileTheServerIsSilentAtTheBind_IsCancelledNotTimedOut()
    {
        using var caller = new CancellationTokenSource();
        var server = new SilentServerConnection(caller.Cancel, new byte[]?[] { null });

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            () => RunWithAsync(TlsUrl, new FiringTimeProvider(), new NetworkCredential("cn=a", "b"), caller.Token, server));
    }

    [TestMethod]
    public async Task ExecuteAsync_LdapServerClosesAtTheLogonBindsFirstRead_LogsOnAndSearchesOnANewConnection()
    {
        var clock = new FiringTimeProvider();
        var replacement = Server(
            clock,
            Hex.Bytes(Done(2)),
            Hex.Bytes(Done(3)),
            Hex.Bytes(Done(4)),
            Hex.Bytes(SicilyChallenge(5)),
            Hex.Bytes(BindReply(6, 0)),
            Hex.Bytes(Sealed(0, Done(7))));

        TransferResult result = await RunWithAsync(PlainUrl, clock, null, default, Server(clock), replacement);

        Assert.AreEqual(TransferResult.Success(0), result);
    }

    [TestMethod]
    public async Task ExecuteAsync_LdapServerClosesAtTheLogonBindAndAgainOnTheNewConnection_FailsWith38ServerDown()
    {
        var clock = new FiringTimeProvider();
        var first = Server(clock, Hex.Bytes(Done(1)), Hex.Bytes(Done(2)), Hex.Bytes(Done(3)));

        TransferResult result = await RunWithAsync(PlainUrl, clock, null, default, first, Server(clock));

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind Server Down"), result);
    }

    private static SilentServerConnection Server(FiringTimeProvider clock, params byte[]?[] reads) => new(clock.Elapse, reads);

    private static Task<TransferResult> RunOnAsync(string url, FiringTimeProvider clock, params IConnection[] winLdap) =>
        RunWithAsync(url, clock, new NetworkCredential("cn=a", "b"), default, winLdap);


    // Over ldap:// curl's own connection comes first and carries no bytes; over ldaps with -u it is the one bound on.
    private static async Task<TransferResult> RunWithAsync(string url, FiringTimeProvider clock, NetworkCredential? credentials, CancellationToken cancellationToken, params IConnection[] winLdap)
    {
        IEnumerable<IConnection> curls = url == PlainUrl ? [new ScriptedConnection()] : [];
        var connector = new QueuedConnector([.. curls, .. winLdap]);
        var handler = new LdapProtocolHandler(connector, LdapDialect.WinLdap, new FakeLogonTokenSource(2, NtlmNegotiate, NtlmAuthenticate));
        var context = new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Credentials = credentials,
            TimeProvider = clock,
            CancellationToken = cancellationToken,
        };

        return await handler.ExecuteAsync(context);
    }

    private sealed class QueuedConnector(IConnection[] connections) : IConnector
    {
        private int next;

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            ValueTask.FromResult(ConnectResult.Connected(connections[next++]));
    }
}
