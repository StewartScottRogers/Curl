using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// STD-497 (BL-7040, ADR-1997): what the OpenSSL build makes of the alerts, the empty records and the closes a server sends
/// during and after the handshake, each measured by answering curl 8.24.0 (<c>curlimages/curl:8.24.0</c>, OpenSSL 3.5.10) with
/// the same bytes from a loopback server.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    [TestMethod]
    [DataRow("150303000102", "error:0A0000CD:SSL routines::invalid alert", 0x0304, (byte)10, DisplayName = "an alert of one byte")]
    [DataRow("15030300020328", "error:0A0000F6:SSL routines::unknown alert type", 0x0304, (byte)47, DisplayName = "an alert of level 3")]
    [DataRow("15030300020164", "error:0A000153:SSL routines::no renegotiation", 0x0304, (byte)40, DisplayName = "a no_renegotiation warning")]
    public async Task AuthenticateAsClientAsync_OpenSslBuildServerSendsAnAlertItDoesNotTake_NamesTheErrorAndTracesItsOwnAlert(string answer, string error, int version, byte alert)
    {
        var events = new RecordingTransferEvents();

        var (result, _) = await HandshakeWithServerAnsweringAsync(OpenSslBuild, Convert.FromHexString(answer), DefaultRangeInsecure, events);

        AssertRefusedWith(result, events, error, version, alert);
    }

    [TestMethod]
    [DataRow("15030300020170", 5, "error:0A000199:SSL routines::too many warn alerts", DisplayName = "a fifth warning in a row")]
    [DataRow("1603030000", 33, "error:0A00012A:SSL routines::record too small", DisplayName = "a 33rd empty handshake record in a row")]
    [DataRow("1403030000", 33, "error:0A00012A:SSL routines::record too small", DisplayName = "a 33rd empty change_cipher_spec record in a row")]
    public async Task AuthenticateAsClientAsync_OpenSslBuildServerSendsOneRecordTooManyToPassOver_NamesTheErrorAndTracesUnexpectedMessage(string record, int count, string error)
    {
        var events = new RecordingTransferEvents();
        var answer = Convert.FromHexString(string.Concat(Enumerable.Repeat(record, count)));

        var (result, _) = await HandshakeWithServerAnsweringAsync(OpenSslBuild, answer, DefaultRangeInsecure, events);

        AssertRefusedWith(result, events, error, 0x0304, 10);
    }

    // curl's failure text comes first, then SSL_connect's own error with the server's host and port, and a space.
    [TestMethod]
    [DataRow(OpenSslBuild, true)]
    [DataRow(SchannelBuild, false)]
    public async Task AuthenticateAsClientAsync_ServerSendsCloseNotify_NamesTheZeroReturnOnlyInTheOpenSslBuild(bool matchesSchannelBuild, bool isNamed)
    {
        var events = new RecordingTransferEvents();

        var (result, _) = await HandshakeWithServerAnsweringAsync(matchesSchannelBuild, [0x15, 3, 3, 0, 2, 1, 0], DefaultRangeInsecure, events);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(isNamed, events.Info[^1] == $"OpenSSL SSL_connect: SSL_ERROR_ZERO_RETURN in connection to {CertificateHost}:{ServerEndPoint.Port} ");
    }

    [TestMethod]
    public async Task ReadAsync_OpenSslBuildServerEndsWithoutCloseNotify_TracesDecodeErrorAndNamesTheReadsErrorBeforeCurlsText()
    {
        const string MissingCloseNotify = "Unexpected TLS EOF (missing close_notify)";
        using var pki = new OcspTestPki();
        var (client, serverStream) = InMemoryDuplexStream.CreatePair();
        var records = new Tls13RecordTestServer(serverStream, new Tls13TestServer(pki.LeafCredential));
        var serverTask = Task.Run(async () =>
        {
            await records.HandshakeAsync();
            await serverStream.DisposeAsync();
        });
        var events = new RecordingTransferEvents();
        var result = await Provider(new TlsClientOptions(Insecure: true, MinimumVersion: TlsVersion.Tls13), OpenSslBuild)
            .AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, events, CancellationToken.None);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await serverTask;
        events.TlsMessages.Clear();

        var failure = await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(async () => await result.Connection!.ReadAsync(new byte[8], CancellationToken.None));

        Assert.AreEqual(MissingCloseNotify, failure.Message);
        CollectionAssert.AreEqual(
            new[] { "OpenSSL SSL_read: OpenSSL/3.5.5: error:0A000126:SSL routines::unexpected eof while reading", MissingCloseNotify },
            events.Info.TakeLast(2).ToArray());
        Assert.IsEmpty(failure.VerboseLines);
        CollectionAssert.AreEqual((string[])[TlsFailureMessages.OpenSslWriteAfterEndFailure], failure.RefusedSendVerboseLines.ToArray());
        CollectionAssert.AreEqual(new[] { "True 0304 0232" }, events.TlsMessages.Select(message => $"{message.Sent} {message.ProtocolVersion:X4} {Convert.ToHexString(message.Bytes.Span)}").ToArray());
        Assert.AreEqual("1503030002", Convert.ToHexString(events.TlsRecordHeaders[^1].Bytes.Span));
        var refused = await Assert.ThrowsExactlyAsync<IOException>(async () => await result.Connection!.WriteAsync(new byte[1], CancellationToken.None));
        Assert.AreEqual(TlsFailureMessages.OpenSslWriteAfterEndFailure, refused.Message);
        await result.Connection!.DisposeAsync();
    }

    // The Schannel build writes the end's own line under -v when the transfer fails with it (BL-7597).
    [TestMethod]
    public async Task ReadAsync_SchannelBuildServerEndsWithoutCloseNotify_CarriesCurlsLine()
    {
        using var pki = new OcspTestPki();
        var (client, serverStream) = InMemoryDuplexStream.CreatePair();
        var records = new Tls13RecordTestServer(serverStream, new Tls13TestServer(pki.LeafCredential));
        var serverTask = Task.Run(async () =>
        {
            await records.HandshakeAsync();
            await serverStream.DisposeAsync();
        });
        var result = await Provider(new TlsClientOptions(Insecure: true, MinimumVersion: TlsVersion.Tls13), SchannelBuild)
            .AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, new RecordingTransferEvents(), CancellationToken.None);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await serverTask;

        var failure = await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(async () => await result.Connection!.ReadAsync(new byte[8], CancellationToken.None));

        CollectionAssert.AreEqual((string[])[failure.Message], failure.VerboseLines.ToArray());
        Assert.IsEmpty(failure.RefusedSendVerboseLines);
        await result.Connection!.DisposeAsync();
    }

    // STD-495 (BL-7041, ADR-1998): the Schannel build offers a cipher list up to TLS 1.2 only, and warns because the range given reached TLS 1.3.
    [TestMethod]
    [DataRow("CALG_AES_256", TlsVersion.SystemDefault, true)]
    [DataRow("bogus", TlsVersion.SystemDefault, true)]
    [DataRow("CALG_AES_256", TlsVersion.Tls12, false)]
    public async Task AuthenticateAsClientAsync_SchannelBuildWithACipherList_SaysThatItGivesUpTls13(string ciphers, TlsVersion maximum, bool expected)
    {
        var events = new RecordingTransferEvents();

        await HandshakeAsync(Provider(new TlsClientOptions(Insecure: true, Ciphers: ciphers, MaximumVersion: maximum), SchannelBuild), CertificateHost, events);

        Assert.AreEqual(expected, events.TlsEvents.OfType<TlsTrustEvent>().Single().HasCipherList);
    }

    private static void AssertRefusedWith(ConnectResult result, RecordingTransferEvents events, string error, int version, byte alert)
    {
        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual("TLS connect error: " + error, result.ErrorMessage);
        var sent = events.TlsMessages.Single(message => message.Sent && message.ContentType == Protocol.Abstractions.TlsContentType.Alert);
        Assert.AreEqual(version, sent.ProtocolVersion);
        CollectionAssert.AreEqual(new byte[] { 2, alert }, sent.Bytes.ToArray());
    }
}
