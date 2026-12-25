using System.Net;

namespace Curl.Protocol.Abstractions;

/// <summary>Pins that <see cref="KeptOpenConnection" /> passes everything through and leaves its connection open.</summary>
[TestClass]
public sealed class KeptOpenConnectionTests
{
    [TestMethod]
    public async Task KeptOpenConnection_PassesEveryCallThroughToItsConnection()
    {
        RecordedConnection plaintext = new();
        KeptOpenConnection kept = new(plaintext);
        byte[] buffer = new byte[4];

        int read = await kept.ReadAsync(buffer, CancellationToken.None);
        await kept.WriteAsync(new byte[] { 7 }, CancellationToken.None);
        await kept.FlushAsync(CancellationToken.None);

        Assert.AreSame(plaintext, kept.Plaintext);
        Assert.IsTrue(kept.IsSecure);
        Assert.AreSame(plaintext.RemoteEndPoint, kept.RemoteEndPoint);
        Assert.AreSame(plaintext.LocalEndPoint, kept.LocalEndPoint);
        Assert.AreEqual((nint)5, kept.SocketHandle);
        Assert.AreSame(plaintext.TlsSessionPeer, kept.TlsSessionPeer);
        Assert.AreEqual(1, read);
        Assert.AreEqual(1, plaintext.Written);
        Assert.IsTrue(plaintext.IsFlushed);
    }

    [TestMethod]
    public async Task DisposeAsync_LeavesItsConnectionOpen()
    {
        RecordedConnection plaintext = new();

        await new KeptOpenConnection(plaintext).DisposeAsync();

        Assert.IsFalse(plaintext.IsDisposed);
    }

    private sealed class RecordedConnection : IConnection
    {
        public bool IsSecure => true;

        public EndPoint? RemoteEndPoint { get; } = new IPEndPoint(IPAddress.Loopback, 389);

        public EndPoint? LocalEndPoint { get; } = new IPEndPoint(IPAddress.Loopback, 50000);

        public nint? SocketHandle => 5;

        public TlsSessionPeer? TlsSessionPeer { get; } = new("ldap", "ldap.example", 389);

        public int Written { get; private set; }

        public bool IsFlushed { get; private set; }

        public bool IsDisposed { get; private set; }

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => ValueTask.FromResult(1);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            Written += buffer.Length;
            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken)
        {
            IsFlushed = true;
            return ValueTask.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
