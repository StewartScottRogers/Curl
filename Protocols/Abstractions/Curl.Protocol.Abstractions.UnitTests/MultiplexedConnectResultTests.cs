using System.Net;
using Curl.Testing;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// Pins the two ways a <see cref="MultiplexedConnectResult" /> may be built, and the
/// invariant that a connection is present exactly when the exit code is
/// <see cref="CurlExitCode.Ok" />.
/// </summary>
[TestClass]
public sealed class MultiplexedConnectResultTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void Connected_WithNullConnection_ThrowsArgumentNullException()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        IMultiplexedConnection? connection = null;
        diagnostics.Arrange("connection", connection);

        var exception = Assert.ThrowsExactly<ArgumentNullException>(
            () => MultiplexedConnectResult.Connected(connection!, null));

        diagnostics.Act("param name", exception.ParamName);
        diagnostics.Assert("param name", "connection", exception.ParamName);
        Assert.AreEqual("connection", exception.ParamName);
    }

    [TestMethod]
    public void Connected_WithConnectionAndTimings_CarriesThemWithOkAndNoMessage()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        var connection = new UnusedMultiplexedConnection();
        var timings = new ConnectTimings(100, 150, 300, 300);
        diagnostics.Arrange("timings", timings);

        var result = MultiplexedConnectResult.Connected(connection, timings);
        Assert.IsEmpty(result.PeerCertificates);

        diagnostics.Act("exit code", result.ExitCode);
        diagnostics.Act("error message", result.ErrorMessage);
        diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreSame(connection, result.Connection);
        Assert.AreSame(timings, result.Timings);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsNull(result.ErrorMessage);
    }

    [TestMethod]
    public void Failed_WithOk_ThrowsArgumentOutOfRangeException()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("exit code", CurlExitCode.Ok);

        var exception = Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => MultiplexedConnectResult.Failed(CurlExitCode.Ok, "unused"));

        diagnostics.Act("param name", exception.ParamName);
        diagnostics.Assert("param name", "exitCode", exception.ParamName);
        Assert.AreEqual("exitCode", exception.ParamName);
    }

    [TestMethod]
    public void Failed_WithQuicConnectError_CarriesCodeAndMessageWithNoConnectionOrTimings()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("exit code", CurlExitCode.QuicConnectError);

        var result = MultiplexedConnectResult.Failed(CurlExitCode.QuicConnectError, "QUIC connection lacks 3 uni streams to run HTTP/3");

        diagnostics.Act("exit code", result.ExitCode);
        diagnostics.Act("error message", result.ErrorMessage);
        diagnostics.Diff("error message", "QUIC connection lacks 3 uni streams to run HTTP/3", result.ErrorMessage!);
        Assert.IsNull(result.Connection);
        Assert.IsNull(result.Timings);
        Assert.AreEqual(CurlExitCode.QuicConnectError, result.ExitCode);
        Assert.AreEqual("QUIC connection lacks 3 uni streams to run HTTP/3", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenNotOverridden_FailsWithCouldntConnect()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        IConnector connector = new TcpOnlyConnector();
        diagnostics.Arrange("target", "example.com:443 tls");

        var result = await connector.ConnectMultiplexedAsync(new ConnectTarget("example.com", 443, true), CancellationToken.None);

        diagnostics.Act("exit code", result.ExitCode);
        diagnostics.Act("error message", result.ErrorMessage);
        diagnostics.Diff("error message", "QUIC is not available on this connector", result.ErrorMessage!);
        Assert.IsNull(result.Connection);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("QUIC is not available on this connector", result.ErrorMessage);
    }

    [TestMethod]
    public void ToConnectResult_OfASuccess_CarriesTheSessionTimingsLocalEndPointAndProtocol()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        var quic = new UnusedMultiplexedConnection { LocalEndPoint = new IPEndPoint(IPAddress.Loopback, 4433) };
        var timings = new ConnectTimings(1, null, 2, 2);
        var session = new SessionConnection();
        IMultiplexedConnection? opened = null;
        IReadOnlyList<ReadOnlyMemory<byte>> chain = [new byte[] { 0x30 }];
        diagnostics.Arrange("local end point", quic.LocalEndPoint);
        diagnostics.Arrange("timings", timings);

        var result = MultiplexedConnectResult.Connected(quic, timings, chain).ToConnectResult(connection =>
        {
            opened = connection;
            return session;
        });

        diagnostics.Act("application protocol", result.ApplicationProtocol);
        diagnostics.Act("local end point", result.LocalEndPoint);
        diagnostics.Act("exit code", result.ExitCode);
        diagnostics.Assert("application protocol", "h3", result.ApplicationProtocol);
        Assert.AreSame(quic, opened);
        Assert.AreSame(session, result.Connection);
        Assert.AreSame(timings, result.Timings);
        Assert.AreSame(chain, result.PeerCertificates);
        Assert.AreEqual(new IPEndPoint(IPAddress.Loopback, 4433), result.LocalEndPoint);
        Assert.AreEqual("h3", result.ApplicationProtocol);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public void ToConnectResult_OfAFailure_CarriesItsExitCodeAndMessageAndOpensNoSession()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("exit code", CurlExitCode.QuicConnectError);

        var result = MultiplexedConnectResult.Failed(CurlExitCode.QuicConnectError, "no").ToConnectResult(_ => throw new AssertFailedException("opened"));

        diagnostics.Act("exit code", result.ExitCode);
        diagnostics.Act("error message", result.ErrorMessage);
        diagnostics.Assert("exit code", CurlExitCode.QuicConnectError, result.ExitCode);
        Assert.IsNull(result.Connection);
        Assert.AreEqual(CurlExitCode.QuicConnectError, result.ExitCode);
        Assert.AreEqual("no", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void WithPeerCertificates_OfAFailure_GivesTheConnectResultTheCertificatesAndKeepsTheRest(bool refusedBeforeOpening)
    {
        IReadOnlyList<ReadOnlyMemory<byte>> chain = [new byte[] { 0x30 }];
        var failed = refusedBeforeOpening
            ? MultiplexedConnectResult.RefusedBeforeOpening(CurlExitCode.PeerFailedVerification, "no")
            : MultiplexedConnectResult.Failed(CurlExitCode.PeerFailedVerification, "no");

        var listed = failed.WithPeerCertificates(chain);
        var connect = listed.ToConnectResult(_ => throw new AssertFailedException("opened"));

        Assert.IsEmpty(failed.PeerCertificates);
        Assert.AreEqual(refusedBeforeOpening, listed.IsRefusedBeforeOpening);
        Assert.AreSame(chain, connect.PeerCertificates);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, connect.ExitCode);
        Assert.AreEqual("no", connect.ErrorMessage);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void WithConnectReply_OfASuccessOrAFailure_GivesTheConnectResultTheReplyAndKeepsTheRest(bool connected)
    {
        var timings = new ConnectTimings(1, null, 2, 2);
        IReadOnlyList<ReadOnlyMemory<byte>> chain = [new byte[] { 0x30 }];
        var result = connected
            ? MultiplexedConnectResult.Connected(new UnusedMultiplexedConnection(), timings)
            : MultiplexedConnectResult.RefusedBeforeOpening(CurlExitCode.WeirdServerReply, "no");

        var replied = result.WithConnectReply(403, 2, 44).WithPeerCertificates(chain);
        var connect = replied.ToConnectResult(_ => new SessionConnection());

        Assert.AreEqual(connected, connect.Connection is not null);
        Assert.AreEqual(connected ? CurlExitCode.Ok : CurlExitCode.WeirdServerReply, connect.ExitCode);
        Assert.AreSame(connected ? timings : null, connect.Timings);
        Assert.AreEqual(!connected, replied.IsRefusedBeforeOpening);
        Assert.AreSame(chain, connect.PeerCertificates);
        Assert.AreEqual(403, connect.ProxyConnectResponseCode);
        Assert.AreEqual(2, connect.ConnectReplyHeadersStored);
        Assert.AreEqual(44L, connect.ProxyConnectHeaderBytes);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void WithTcpConnectedBeforeFailure_OfAFailure_IsKeptByTheOtherCopiesAndTheConnectResult(bool connected)
    {
        var failed = MultiplexedConnectResult.Failed(CurlExitCode.RecvError, "gone").WithTcpConnectedBeforeFailure(connected);

        var copy = failed.WithConnectReply(200, 2, 52).WithPeerCertificates([]);

        Assert.AreEqual(connected, copy.IsTcpConnectedBeforeFailure);
        Assert.AreEqual(connected, copy.ToConnectResult(_ => new SessionConnection()).IsTcpConnectedBeforeFailure);
        Assert.AreEqual("gone", copy.ErrorMessage);
    }

    [TestMethod]
    [DataRow(true, -1)]
    [DataRow(false, 0)]
    public void ToConnectResult_OfAFailure_NumbersNoConnectionOnlyWhenRefusedBeforeOpening(bool refused, int expectedNumber)
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("refused before opening", refused);
        var result = refused
            ? MultiplexedConnectResult.RefusedBeforeOpening(CurlExitCode.UrlMalformat, "no")
            : MultiplexedConnectResult.Failed(CurlExitCode.UrlMalformat, "no");

        var connect = result.ToConnectResult(_ => throw new AssertFailedException("opened"));

        diagnostics.Assert("connection number", expectedNumber, connect.ConnectionNumber);
        Assert.AreEqual(refused, result.IsRefusedBeforeOpening);
        Assert.AreEqual(expectedNumber, connect.ConnectionNumber);
        Assert.AreEqual(CurlExitCode.UrlMalformat, connect.ExitCode);
        Assert.AreEqual("no", connect.ErrorMessage);
    }

    [TestMethod]
    public void RefusedBeforeOpening_WithOk_ThrowsArgumentOutOfRangeException()
    {
        var exception = Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => MultiplexedConnectResult.RefusedBeforeOpening(CurlExitCode.Ok, "unused"));

        TestDiagnostics.For(TestContext).Assert("param name", "exitCode", exception.ParamName);
        Assert.AreEqual("exitCode", exception.ParamName);
    }

    [TestMethod]
    public void ToConnectResult_WithoutASessionBuilder_Throws()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        var result = MultiplexedConnectResult.Failed(CurlExitCode.QuicConnectError, "no");
        diagnostics.Arrange("session builder", null);

        var exception = Assert.ThrowsExactly<ArgumentNullException>(() => result.ToConnectResult(null!));

        diagnostics.Act("param name", exception.ParamName);
        diagnostics.Assert("exception type", nameof(ArgumentNullException), exception.GetType().Name);
    }

    [TestMethod]
    public async Task ConnectMultiplexedSessionAsync_WhenNotOverridden_GivesTheQuicConnectAsAConnectResult()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        IConnector connector = new TcpOnlyConnector();
        diagnostics.Arrange("target", "example.com:443 tls");

        var result = await connector.ConnectMultiplexedSessionAsync(new ConnectTarget("example.com", 443, true), _ => new SessionConnection(), CancellationToken.None);

        diagnostics.Act("exit code", result.ExitCode);
        diagnostics.Act("error message", result.ErrorMessage);
        diagnostics.Diff("error message", "QUIC is not available on this connector", result.ErrorMessage!);
        Assert.IsNull(result.Connection);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("QUIC is not available on this connector", result.ErrorMessage);
    }

    [TestMethod]
    public void BidirectionalStreamLimit_WhenNotOverridden_IsUnknown()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        IMultiplexedConnection quic = new UnusedMultiplexedConnection();
        diagnostics.Arrange("connection", quic.GetType().Name);

        diagnostics.Act("bidirectional stream limit", quic.BidirectionalStreamLimit);
        diagnostics.Assert("bidirectional stream limit", null, quic.BidirectionalStreamLimit);
        Assert.IsNull(quic.BidirectionalStreamLimit);
    }

    private sealed class SessionConnection : IConnection
    {
        public bool IsSecure => true;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask FlushAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class TcpOnlyConnector : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class UnusedMultiplexedConnection : IMultiplexedConnection
    {
        public EndPoint? RemoteEndPoint => null;

        public EndPoint? LocalEndPoint { get; init; }

        public string ApplicationProtocol => "h3";

        public ValueTask<IMultiplexedStream> OpenBidirectionalStreamAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<IMultiplexedStream> OpenUnidirectionalStreamAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<IMultiplexedStream> AcceptUnidirectionalStreamAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask CloseAsync(long applicationErrorCode, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
