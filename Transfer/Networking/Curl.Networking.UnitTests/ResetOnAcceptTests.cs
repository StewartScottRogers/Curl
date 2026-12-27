using System.Net;
using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// A server that accepts a connection and resets it before .NET reads the connect's outcome, which ends
/// that connect with <see cref="SocketError.ConnectionReset" /> on Linux. curl 8.24.0 has seen the connect
/// succeed: a TLS handshake ends <c>Send failure</c>, a cleartext request <c>Recv failure</c>
/// (measured, BL-7388, ADR-1978).
/// </summary>
[TestClass]
public sealed class ResetOnAcceptTests
{
    private static readonly IPEndPoint Server = new(IPAddress.Loopback, 47500);

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ConnectAsync_ResetOnAcceptingATlsConnection_IsASendFailure(bool matchesSchannelBuild)
    {
        var provider = new SslStreamTlsProvider(new TlsClientOptions(Insecure: true), matchesSchannelBuild);
        var connector = Connector(SocketError.ConnectionReset, provider);

        var result = await connector.ConnectAsync(new ConnectTarget("127.0.0.1", 47500, UseTls: true), CancellationToken.None);

        Diagnostics.Assert("exit code", CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        StringAssert.StartsWith(result.ErrorMessage, "Send failure: ");
    }

    [TestMethod]
    public async Task ConnectAsync_ResetOnAcceptingACleartextConnection_TakesTheRequestAndFailsTheRead()
    {
        var connector = Connector(SocketError.ConnectionReset);

        var result = await connector.ConnectAsync(new ConnectTarget("127.0.0.1", 47500, UseTls: false), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await using var connection = result.Connection!;
        await connection.WriteAsync("GET / HTTP/1.1\r\n\r\n"u8.ToArray(), CancellationToken.None);
        await connection.FlushAsync(CancellationToken.None);
        var failure = await Assert.ThrowsExactlyAsync<IOException>(async () => await connection.ReadAsync(new byte[1], CancellationToken.None));
        Diagnostics.Act("read failure", failure.Message);
        Assert.AreEqual(SocketError.ConnectionReset, ((SocketException)failure.InnerException!).SocketErrorCode);
        Assert.IsFalse(connection.IsSecure);
        Assert.AreEqual(Server, connection.RemoteEndPoint);
    }

    [TestMethod]
    public async Task ConnectAsync_RefusedConnect_StaysCouldNotConnect()
    {
        var connector = Connector(SocketError.ConnectionRefused);

        var result = await connector.ConnectAsync(new ConnectTarget("127.0.0.1", 47500, UseTls: false), CancellationToken.None);

        Diagnostics.Assert("exit code", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.IsTrue(result.IsConnectionRefused);
    }

    [TestMethod]
    [DataRow("127.0.0.1", "0.0.0.0")]
    [DataRow("::1", "::")]
    public async Task DialAsync_ResetWithNoLocalEndKnown_ReportsAnyAddressOfTheFamily(string server, string local)
    {
        var dialer = new ResetOnAcceptTcpDialer(ResettingDialer(SocketError.ConnectionReset));

        var dialed = await dialer.DialAsync(new IPEndPoint(IPAddress.Parse(server), 47500), CancellationToken.None);

        Diagnostics.Act("local end point", dialed.LocalEndPoint);
        Assert.AreEqual(new IPEndPoint(IPAddress.Parse(local), 0), dialed.LocalEndPoint);
        Assert.AreEqual(dialed.LocalEndPoint, dialed.Connection.LocalEndPoint);
    }

    [TestMethod]
    public async Task DialAsync_ResetOnABoundSocket_ReportsItsLocalEnd()
    {
        var bound = new IPEndPoint(IPAddress.Loopback, 50123);
        var dialer = new ResetOnAcceptTcpDialer(new FakeTcpDialer
        {
            DialOutcome = _ => throw new BoundConnectFailedException(SocketError.ConnectionReset, "reset", bound),
        });

        var dialed = await dialer.DialAsync(Server, CancellationToken.None);

        Diagnostics.Act("local end point", dialed.LocalEndPoint);
        Assert.AreEqual(bound, dialed.LocalEndPoint);
    }

    [TestMethod]
    public async Task OtherDialerMembers_AreThoseOfTheInnerDialer()
    {
        var refusal = new SocketException((int)SocketError.AccessDenied);
        var inner = new FakeTcpDialer
        {
            DialOutcome = _ => new ResetOnAcceptConnection(Server, Server),
            UnixSocketDialOutcome = _ => new ResetOnAcceptConnection(Server, Server),
            SocketOpenOutcome = _ => refusal,
        };
        var dialer = new ResetOnAcceptTcpDialer(inner);

        await dialer.DialFromAsync(Server, Server, 1, CancellationToken.None);
        await dialer.DialUnixSocketAsync(new UnixSocketAddress("/tmp/socket", IsAbstract: false), CancellationToken.None);

        Diagnostics.Act("bound dials", inner.BoundDials.Count);
        Assert.HasCount(1, inner.BoundDials);
        Assert.HasCount(1, inner.DialedUnixSockets);
        Assert.AreSame(refusal, dialer.FailureToOpenSocket(AddressFamily.InterNetwork));
    }

    private static FakeTcpDialer ResettingDialer(SocketError error) => new() { DialOutcome = _ => throw new SocketException((int)error) };

    private static TcpConnector Connector(SocketError error, ITlsProvider? tlsProvider = null) =>
        new(new FakeDnsResolver(IPAddress.Loopback), ResettingDialer(error), tlsProvider ?? new FakeTlsProvider(), new ManualTimeProvider());
}
