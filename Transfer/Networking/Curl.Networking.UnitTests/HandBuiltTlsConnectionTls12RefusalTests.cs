using System.Net;
using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// BL-7630: over TLS 1.2, once the server has asked for a client certificate and before any plaintext, curl 8.24.0's
/// Schannel build names whichever alert ends the read <c>SEC_E_DECRYPT_FAILURE</c>, and ends with the send that met the
/// server's reset, on the hand-built route that <c>--cert</c> from a file takes.
/// </summary>
[TestClass]
public sealed class HandBuiltTlsConnectionTls12RefusalTests
{
    private const string AlertText = "schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326) - unused";

    private const string DecryptFailureText =
        "schannel: failed to read data from server: SEC_E_DECRYPT_FAILURE (0x80090330) - The specified data could not be decrypted.";

    private const string UntrustedRootText =
        "schannel: failed to read data from server: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.";

    private static HandBuiltTlsConnection Connection(Stream tls, bool certificateRequested, ConnectionStream? resetAfterAlert = null) =>
        new(tls, new StallingConnection(), null, string.Empty, matchesOpenSslBuild: false)
        {
            AlertReadFailureMessage = AlertText,
            Tls12CertificateRequested = certificateRequested,
            ResetAfterAlertTransport = resetAfterAlert,
        };

    private static async Task<IOException> ReadFailureAsync(HandBuiltTlsConnection connection) =>
        await Assert.ThrowsAsync<IOException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));

    [TestMethod]
    [DataRow(true, DecryptFailureText, DisplayName = "certificate asked for")]
    [DataRow(false, UntrustedRootText, DisplayName = "no certificate asked for")]
    public async Task ReadAsync_ServerAlert_IsDecryptFailureOnceACertificateWasAskedFor(bool certificateRequested, string expected) =>
        Assert.AreEqual(expected, (await ReadFailureAsync(Connection(new RefusingStream(), certificateRequested))).Message);

    [TestMethod]
    [DataRow(true, "Recv failure: Connection was aborted", DisplayName = "something sent: aborted")]
    [DataRow(false, "Recv failure: Connection was reset", DisplayName = "nothing sent: reset (BL-7631)")]
    public async Task ReadAsync_ServerAlertThenReset_IsTheFailedReceive(bool sends, string expected)
    {
        await using var transport = new ConnectionStream(new ResettingConnection());

        var connection = Connection(new RefusingStream(), certificateRequested: true, transport);
        if (sends)
        {
            await connection.WriteAsync(new byte[1], CancellationToken.None);
        }

        Assert.AreEqual(expected, (await ReadFailureAsync(connection)).Message);
    }

    [TestMethod]
    public async Task ReadAsync_ServerAlertAfterPlaintext_NamesTheAlert()
    {
        var connection = Connection(new RefusingStream { PlaintextReads = 1 }, certificateRequested: true);
        await connection.ReadAsync(new byte[8], CancellationToken.None);

        Assert.AreEqual(UntrustedRootText, (await ReadFailureAsync(connection)).Message);
    }

    [TestMethod]
    [DataRow(true, false, DisplayName = "certificate asked for: the send failure stands")]
    [DataRow(false, true, DisplayName = "no certificate asked for: the alert is read")]
    public async Task ReadAsync_AfterASendThatMetTheReset_GivesAReasonOnlyWithoutACertificateRequest(bool certificateRequested, bool readsAlert)
    {
        var connection = Connection(new RefusingStream { FailsWrites = true }, certificateRequested);
        await Assert.ThrowsExactlyAsync<IOException>(async () => await connection.WriteAsync(new byte[1], CancellationToken.None));

        Assert.AreEqual(readsAlert, await ReadFailureAsync(connection) is MissingCloseNotifyException);
    }

    [TestMethod]
    public async Task ReadAsync_AfterASendThatMetTheReset_ReadsAResponseAlreadyWaiting()
    {
        var connection = Connection(new RefusingStream { PlaintextReads = 1, FailsWrites = true }, certificateRequested: true);
        await Assert.ThrowsExactlyAsync<IOException>(async () => await connection.WriteAsync(new byte[1], CancellationToken.None));

        Assert.AreEqual(1, await connection.ReadAsync(new byte[8], CancellationToken.None));
        Assert.AreEqual(UntrustedRootText, (await ReadFailureAsync(connection)).Message);
    }

    [TestMethod]
    [DataRow(RefusingEnd.Alert, DisplayName = "alert")]
    [DataRow(RefusingEnd.Reset, DisplayName = "reset")]
    [DataRow(RefusingEnd.BareEnd, DisplayName = "end without close_notify")]
    public async Task ReadAsync_AfterASendThatMetTheReset_LeavesTheSendFailureStanding(RefusingEnd end)
    {
        var connection = Connection(new RefusingStream { FailsWrites = true, End = end }, certificateRequested: true);
        await Assert.ThrowsExactlyAsync<IOException>(async () => await connection.WriteAsync(new byte[1], CancellationToken.None));

        await Assert.ThrowsExactlyAsync<RequestMetResetException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));
    }

    public enum RefusingEnd
    {
        Alert,
        Reset,
        BareEnd,
    }

    // Gives one byte at each of the first reads, then ends as End says; a write may meet the reset.
    private sealed class RefusingStream : MemoryStream
    {
        public int PlaintextReads { get; set; }

        public bool FailsWrites { get; init; }

        public RefusingEnd End { get; init; }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            PlaintextReads-- > 0 ? ValueTask.FromResult(1) : End switch
            {
                RefusingEnd.Reset => throw new IOException("read", new SocketException((int)SocketError.ConnectionReset)),
                RefusingEnd.BareEnd => ValueTask.FromResult(0),
                _ => throw new TlsAlertException(TlsAlertDescription.UnknownCa, isFromServer: true),
            };

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            FailsWrites ? throw new IOException("write", new SocketException((int)SocketError.ConnectionReset)) : ValueTask.CompletedTask;
    }

    private sealed class ResettingConnection : IConnection
    {
        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
            ValueTask.FromException<int>(new IOException("read", new SocketException((int)SocketError.ConnectionReset)));

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
