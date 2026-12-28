using System.ComponentModel;
using System.Net.Security;
using System.Security.Authentication;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// A transfer ends with the exit code and the text of the message TLS refused, whatever its protocol made of the failed read
/// (BL-7432, ADR-1993; measured with curl 8.24.0).
/// </summary>
[TestClass]
public sealed class TransferTlsRefusalTests
{
    private const string InvalidToken =
        "schannel: next InitializeSecurityContext failed: SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid";

    private static MissingCloseNotifyException Refusal() => new(InvalidToken) { ExitCode = CurlExitCode.SslConnectError };

    [TestMethod]
    public void NameIn_AFailedReceive_TakesTheExitCodeAndTheText()
    {
        TransferTlsRefusal watch = TransferTlsRefusal.Watch();
        MissingCloseNotifyException refusal = Refusal();

        Assert.AreSame(refusal, TransferTlsRefusal.Note(refusal));

        AssertEndsWith(CurlExitCode.SslConnectError, InvalidToken, watch.NameIn(TransferResult.Failure(CurlExitCode.RecvError, "response reading failed (errno: 0)", 7)));
    }

    [TestMethod]
    public void NameIn_AFailedSend_TakesTheTextAlone()
    {
        TransferTlsRefusal watch = TransferTlsRefusal.Watch();
        TransferTlsRefusal.Note(Refusal());

        AssertEndsWith(CurlExitCode.SendError, InvalidToken, watch.NameIn(TransferResult.Failure(CurlExitCode.SendError, "Failed sending data to the peer", 7)));
    }

    [TestMethod]
    public void NameIn_ATransferThatEndedAnotherWay_IsLeftAsItIs()
    {
        TransferTlsRefusal watch = TransferTlsRefusal.Watch();
        TransferResult failedReceive = TransferResult.Failure(CurlExitCode.RecvError, "Recv failure");
        Assert.AreSame(failedReceive, watch.NameIn(failedReceive));

        TransferTlsRefusal.Note(Refusal());
        TransferResult success = TransferResult.Success(3);
        Assert.AreSame(success, watch.NameIn(success));
    }

    [TestMethod]
    public async Task Note_AnotherTransferBesideThisOne_IsNotNamedInThisOne()
    {
        TransferTlsRefusal watch = TransferTlsRefusal.Watch();
        TransferTlsRefusal beside = await RefusedBesideAsync();
        TransferResult failedReceive = TransferResult.Failure(CurlExitCode.RecvError, "Recv failure");

        Assert.AreSame(failedReceive, watch.NameIn(failedReceive));
        Assert.AreEqual(CurlExitCode.SslConnectError, beside.NameIn(failedReceive).ExitCode);
    }

    [TestMethod]
    public async Task ReadAsync_MessageSchannelRefusesOnceConnected_IsNoted()
    {
        TransferTlsRefusal watch = TransferTlsRefusal.Watch();
        await using SslStream refusing = new ScriptedSslStream(null);
        SslStreamConnection connection = SchannelConnection(refusing, new ConnectionStream(new FakeConnection()));

        await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));

        AssertEndsWith(CurlExitCode.SslConnectError, InvalidToken, watch.NameIn(TransferResult.Failure(CurlExitCode.RecvError, "x", 7)));
    }

    [TestMethod]
    public async Task ReadAsync_MessageSchannelRefusesRightAfterPlaintext_IsNotedBeforeTheNextSend()
    {
        // Two application_data records received at once: the read ends with the first and holds the second.
        byte[] record = [23, 3, 3, 0, 1, 0];
        TransferTlsRefusal watch = TransferTlsRefusal.Watch();
        ConnectionStream transport = new(new ScriptedConnection([.. record, .. record]));
        await using SslStream refusing = new ScriptedSslStream(transport);
        SslStreamConnection connection = SchannelConnection(refusing, transport);

        Assert.AreEqual(1, await connection.ReadAsync(new byte[8], CancellationToken.None));

        AssertEndsWith(CurlExitCode.SendError, InvalidToken, watch.NameIn(TransferResult.Failure(CurlExitCode.SendError, "x", 7)));
    }

    [TestMethod]
    public async Task ReadAsync_MessageTheHandBuiltClientRefuses_IsNoted()
    {
        TransferTlsRefusal watch = TransferTlsRefusal.Watch();
        HandBuiltTlsConnection connection = new(new RefusingStream(), new StallingConnection(), null, string.Empty, matchesOpenSslBuild: true);

        await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));

        AssertEndsWith(
            CurlExitCode.RecvError,
            "OpenSSL SSL_read: OpenSSL/3.5.5: error:0A00009F:SSL routines::length mismatch, errno 0",
            watch.NameIn(TransferResult.Failure(CurlExitCode.RecvError, "response reading failed (errno: 11)", 7)));
    }

    private static async Task<TransferTlsRefusal> RefusedBesideAsync()
    {
        TransferTlsRefusal watch = TransferTlsRefusal.Watch();
        await Task.Yield();
        TransferTlsRefusal.Note(Refusal());
        return watch;
    }

    private static SslStreamConnection SchannelConnection(SslStream sslStream, ConnectionStream transport) =>
        new(sslStream, transport, new FakeConnection(), null, string.Empty, matchesOpenSslBuild: false) { MatchesSchannelBuild = true };

    private static void AssertEndsWith(CurlExitCode exitCode, string message, TransferResult result)
    {
        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        Assert.AreEqual(7, result.BytesTransferred);
    }

    private sealed class RefusingStream : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new TlsAlertException(TlsAlertDescription.DecodeError, isFromServer: false) { ReadFault = TlsReadFault.LengthMismatch };
    }

    // Fails as SslStream does on Windows for a malformed NewSessionTicket: at once, or once it has given the plaintext of the
    // first record of a transport.
    private sealed class ScriptedSslStream(ConnectionStream? transport) : SslStream(new MemoryStream())
    {
        private ConnectionStream? _plaintextOf = transport;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_plaintextOf is { } first)
            {
                _plaintextOf = null;
                Assert.AreEqual(6, await first.ReadAsync(new byte[64], cancellationToken));
                buffer.Span[0] = (byte)'+';
                return 1;
            }

            throw new IOException("The read operation failed, see inner exception.", new AuthenticationException(
                "Authentication failed, see inner exception.",
                new Win32Exception(unchecked((int)0x80090308), "The token supplied to the function is invalid")));
        }
    }
}
