using System.Net;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary><see cref="FirstByteReportingConnection" /> passes every call on and reports the server's first byte (BL-7297).</summary>
[TestClass]
public sealed class FirstByteReportingConnectionTests
{
    [TestMethod]
    public async Task ReadAsync_ThatGivesNoByte_LeavesTheProgressAwaiting_AndAByteEndsIt()
    {
        var progress = new TcpConnectProgress();
        progress.ReportConnecting();
        var inner = new RecordingConnection();
        await using var connection = new FirstByteReportingConnection(inner, progress);

        Assert.AreEqual(0, await connection.ReadAsync(new byte[4], CancellationToken.None));
        Assert.IsTrue(progress.IsAwaitingFirstData);
        inner.ReadLength = 1;
        Assert.AreEqual(1, await connection.ReadAsync(new byte[4], CancellationToken.None));
        Assert.IsFalse(progress.IsAwaitingFirstData);
    }

    [TestMethod]
    public async Task EveryOtherMember_IsPassedOn()
    {
        var inner = new RecordingConnection();
        IConnection connection = new FirstByteReportingConnection(inner, new TcpConnectProgress());

        _ = connection.IsSecure;
        _ = connection.RemoteEndPoint;
        _ = connection.LocalEndPoint;
        _ = connection.SocketHandle;
        _ = connection.TlsSessionPeer;
        _ = connection.Session;
        _ = connection.NegotiateState;
        _ = connection.IsSharedWithAnotherTransfer;
        _ = connection.HasPeerClosed;
        _ = connection.HasInputPending;
        await connection.WriteAsync(new byte[1], CancellationToken.None);
        await connection.WriteWithoutBlockingAsync(new byte[1], CancellationToken.None);
        await connection.FlushAsync(CancellationToken.None);
        connection.MarkReusable();
        connection.TryHoldSession(null!);
        connection.MarkAuthenticatedAs(null!, HttpAuthSchemes.Basic);
        connection.MarkProxyAuthenticatedWithNegotiate();
        await connection.ClearTlsAsync(true, CancellationToken.None);
        await connection.ShutDownSendingAsync(CancellationToken.None);
        await connection.DisposeAsync();

        CollectionAssert.AreEqual(
            new[]
            {
                "IsSecure", "RemoteEndPoint", "LocalEndPoint", "SocketHandle", "TlsSessionPeer", "Session", "NegotiateState",
                "IsSharedWithAnotherTransfer", "HasPeerClosed", "HasInputPending", "Write", "WriteWithoutBlocking", "Flush",
                "MarkReusable", "TryHoldSession", "MarkAuthenticatedAs", "MarkProxyAuthenticatedWithNegotiate", "ClearTls",
                "ShutDownSending", "Dispose",
            },
            inner.Calls);
    }

    private sealed class RecordingConnection : IConnection
    {
        public List<string> Calls { get; } = [];

        public int ReadLength { get; set; }

        public bool IsSecure => Record("IsSecure", false);

        public EndPoint? RemoteEndPoint => Record<EndPoint?>("RemoteEndPoint", null);

        public EndPoint? LocalEndPoint => Record<EndPoint?>("LocalEndPoint", null);

        public nint? SocketHandle => Record<nint?>("SocketHandle", null);

        public TlsSessionPeer? TlsSessionPeer => Record<TlsSessionPeer?>("TlsSessionPeer", null);

        public IConnectionSession? Session => Record<IConnectionSession?>("Session", null);

        public HttpNegotiateConnectionState? NegotiateState => Record<HttpNegotiateConnectionState?>("NegotiateState", null);

        public bool IsSharedWithAnotherTransfer => Record("IsSharedWithAnotherTransfer", false);

        public bool HasPeerClosed => Record("HasPeerClosed", false);

        public bool HasInputPending => Record("HasInputPending", false);

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => ValueTask.FromResult(ReadLength);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => Record("Write", ValueTask.CompletedTask);

        public ValueTask<int> WriteWithoutBlockingAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => Record("WriteWithoutBlocking", ValueTask.FromResult(buffer.Length));

        public ValueTask FlushAsync(CancellationToken cancellationToken) => Record("Flush", ValueTask.CompletedTask);

        public void MarkReusable() => Calls.Add("MarkReusable");

        public bool TryHoldSession(IConnectionSession session) => Record("TryHoldSession", false);

        public void MarkAuthenticatedAs(HttpRequestIdentity identity, HttpAuthSchemes scheme) => Calls.Add("MarkAuthenticatedAs");

        public void MarkProxyAuthenticatedWithNegotiate() => Calls.Add("MarkProxyAuthenticatedWithNegotiate");

        public ValueTask<IConnection?> ClearTlsAsync(bool sendCloseNotifyFirst, CancellationToken cancellationToken) => Record("ClearTls", ValueTask.FromResult<IConnection?>(null));

        public ValueTask ShutDownSendingAsync(CancellationToken cancellationToken) => Record("ShutDownSending", ValueTask.CompletedTask);

        public ValueTask DisposeAsync() => Record("Dispose", ValueTask.CompletedTask);

        private T Record<T>(string member, T value)
        {
            Calls.Add(member);
            return value;
        }
    }
}
