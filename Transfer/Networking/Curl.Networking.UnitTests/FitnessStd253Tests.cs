using System.ComponentModel;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-253 (BL-6440, BL-6494): a TLS 1.3 server that refuses the client certificate sends its alert and resets the
/// socket at once, as a Python <c>ssl</c> server does. curl 8.23.0 (Schannel) under <c>-k</c> is already
/// reading, so it reads the alert and prints its status (<c>SEC_E_ILLEGAL_MESSAGE</c> from an OpenSSL server);
/// verifying the server it reads later, the reset has discarded the alert, and it prints
/// <c>Recv failure: Connection was aborted</c>. Curl follows that real read outcome: under <c>-k</c> its
/// transport posts a read the moment the handshake's last flight is sent, so the alert is read before the
/// reset can discard it, as Windows discards received bytes no read has taken when a reset arrives.
/// </summary>
[TestClass]
public sealed class FitnessStd253Tests
{
    private static readonly byte[] Alert = [0x17, 0x03, 0x03, 0x00, 0x13, 1, 2, 3];

    [TestMethod]
    public async Task ReadAsync_ReadAheadStartedBeforeTheAlertAndReset_ReadsTheAlertThenTheReset()
    {
        var connection = new DiscardingOnResetConnection();
        await using var stream = new ConnectionStream(connection);
        stream.StartReadAhead();

        connection.Deliver(Alert);
        connection.Reset();
        var buffer = new byte[64];
        var read = await stream.ReadAsync(buffer);

        CollectionAssert.AreEqual(Alert, buffer[..read]);
        var failure = await Assert.ThrowsAsync<IOException>(() => stream.ReadAsync(buffer).AsTask());
        Assert.AreEqual(SocketError.ConnectionAborted, ((SocketException)failure.InnerException!).SocketErrorCode);
    }

    [TestMethod]
    public async Task ReadAsync_NoReadAheadAndTheResetCameBeforeTheRead_LosesTheAlertToTheReset()
    {
        var connection = new DiscardingOnResetConnection();
        await using var stream = new ConnectionStream(connection);

        connection.Deliver(Alert);
        connection.Reset();

        var failure = await Assert.ThrowsAsync<IOException>(() => stream.ReadAsync(new byte[64]).AsTask());
        Assert.AreEqual(SocketError.ConnectionAborted, ((SocketException)failure.InnerException!).SocketErrorCode);
    }

    // The hand-built client's handshake has posted one read by then, which must not be lost (BL-7586).
    [TestMethod]
    public async Task ReadAsync_ReadAheadStartedAfterAPostedRead_ServesThatReadThenReadsOn()
    {
        var connection = new DiscardingOnResetConnection();
        await using var stream = new ConnectionStream(connection);
        stream.StartReadAhead();
        stream.StartReadAhead();

        connection.Deliver([1, 2]);
        connection.Deliver(Alert);
        connection.Reset();
        var buffer = new byte[64];

        CollectionAssert.AreEqual(new byte[] { 1, 2 }, buffer[..await stream.ReadAsync(buffer)]);
        CollectionAssert.AreEqual(Alert, buffer[..await stream.ReadAsync(buffer)]);
    }

    [TestMethod]
    public async Task ReadAsync_ReadAheadStartedAfterAPostedReadThatFoundTheEnd_IsTheEnd()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        await using var stream = new ConnectionStream(new StreamConnection(client, null));
        stream.StartReadAhead();
        await server.DisposeAsync();
        stream.StartReadAhead();

        Assert.AreEqual(0, await stream.ReadAsync(new byte[8]));
    }

    [TestMethod]
    [DataRow(true, true, true, DisplayName = "-k in the Schannel build reads ahead")]
    [DataRow(true, false, false, DisplayName = "verifying the server it does not")]
    [DataRow(false, true, false, DisplayName = "nor does the OpenSSL build")]
    public async Task ClearTlsAsync_AfterAHandBuiltTls13Handshake_ServesWhatTheReadAheadTook(bool schannelBuild, bool insecure, bool readsAhead)
    {
        using var pki = new Fakes.Tls13Server.OcspTestPki();
        var (client, serverStream) = InMemoryDuplexStream.CreatePair();
        var records = new Fakes.Tls13Server.Tls13RecordTestServer(serverStream, new Fakes.Tls13Server.Tls13TestServer(pki.LeafCredential));
        var serverTask = records.HandshakeAsync();
        var caFile = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pem");
        await File.WriteAllTextAsync(caFile, pki.Ca.ExportCertificatePem());
        try
        {
            var options = new TlsClientOptions(Insecure: insecure, CaCertificateFile: caFile, SkipRevocationCheck: true, MinimumVersion: TlsVersion.Tls13);
            var provider = new HandBuiltTlsProvider(options, schannelBuild, TimeProvider.System, new FakeClientCertificateStore(), Curl.Tls.SystemTlsRandomSource.Instance);
            var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, null), "localhost", CancellationToken.None);
            Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
            await serverTask;

            await records.SendAsync(Curl.Tls.TlsContentType.Alert, [1, 0]);
            var plain = await result.Connection!.ClearTlsAsync(sendCloseNotifyFirst: false, CancellationToken.None);

            Assert.AreEqual(readsAhead, plain is ReadAheadServedConnection);
        }
        finally
        {
            File.Delete(caFile);
        }
    }

    [TestMethod]
    public async Task ReadAsync_ReadAheadReadMoreThanTheCallerAsks_ServesTheRestToLaterReadsInOrder()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        await using var stream = new ConnectionStream(new StreamConnection(client, null));
        stream.StartReadAhead();

        await server.WriteAsync(new byte[] { 1, 2, 3 });
        var first = new byte[2];
        var firstRead = await stream.ReadAsync(first);
        var second = new byte[2];
        var secondRead = await stream.ReadAsync(second);

        CollectionAssert.AreEqual(new byte[] { 1, 2 }, first[..firstRead]);
        CollectionAssert.AreEqual(new byte[] { 3 }, second[..secondRead]);
    }

    [TestMethod]
    public async Task ReadAsync_ReadAheadReachedTheEnd_ReturnsZeroAndMarksTheTransportEnded()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        await using var stream = new ConnectionStream(new StreamConnection(client, null));
        stream.StartReadAhead();

        await server.DisposeAsync();
        var read = await stream.ReadAsync(new byte[8]);

        Assert.AreEqual(0, read);
        Assert.IsTrue(stream.TransportEnded);
    }

    [TestMethod]
    public async Task ReadAsync_MoreThanTheReadAheadLimitArrives_StopsReadingAheadAndServesEveryByteInOrder()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        await using var stream = new ConnectionStream(new StreamConnection(client, null));
        var sent = new byte[ConnectionStream.ReadAheadLimit + 40_000];
        for (var index = 0; index < sent.Length; index++)
        {
            sent[index] = (byte)(index % 251);
        }

        await server.WriteAsync(sent);
        stream.StartReadAhead();
        var received = new byte[sent.Length];
        var total = 0;
        while (total < received.Length)
        {
            total += await stream.ReadAsync(received.AsMemory(total));
        }

        CollectionAssert.AreEqual(sent, received);
    }

    [TestMethod]
    public async Task ReadAheadUnderInsecure_SchannelInsecureTls13OutsideATunnel_StartsTheReadAhead()
    {
        var connection = new DiscardingOnResetConnection();
        await using var stream = new ConnectionStream(connection);
        var provider = new SslStreamTlsProvider(new TlsClientOptions(Insecure: true), matchesSchannelBuild: true);

        var started = provider.ReadAheadUnderInsecure(stream, insideTlsTunnel: false, SslProtocols.Tls13);

        Assert.IsTrue(started);
        Assert.IsTrue(connection.ReadPending);
    }

    // curl 8.24.0 reads a TLS 1.2 client-certificate refusal before a reset that follows some milliseconds later (BL-7389, BL-7601).
    [TestMethod]
    public async Task ReadAheadUnderInsecure_Tls12AfterACertificateRequest_StartsTheReadAhead()
    {
        var connection = new DiscardingOnResetConnection();
        await using var stream = new ConnectionStream(connection);
        var provider = new SslStreamTlsProvider(new TlsClientOptions(Insecure: true), matchesSchannelBuild: true);

        var started = provider.ReadAheadUnderInsecure(stream, insideTlsTunnel: false, SslProtocols.Tls12, clientCertificateRequested: true);

        Assert.IsTrue(started);
        Assert.IsTrue(connection.ReadPending);
    }

    [TestMethod]
    [DataRow(false, true, false, SslProtocols.Tls13)]
    [DataRow(true, false, false, SslProtocols.Tls13)]
    [DataRow(true, true, true, SslProtocols.Tls13)]
    [DataRow(true, true, false, SslProtocols.Tls12)]
    public async Task ReadAheadUnderInsecure_AnyConditionMissing_PostsNoRead(
        bool matchesSchannelBuild, bool insecure, bool insideTlsTunnel, SslProtocols protocol)
    {
        var connection = new DiscardingOnResetConnection();
        await using var stream = new ConnectionStream(connection);
        var provider = new SslStreamTlsProvider(new TlsClientOptions(Insecure: insecure), matchesSchannelBuild);

        var started = provider.ReadAheadUnderInsecure(stream, insideTlsTunnel, protocol);

        Assert.IsFalse(started);
        Assert.IsFalse(connection.ReadPending);
    }

    internal const string UntrustedRootReadText =
        "schannel: failed to read data from server: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.";

    private const string AbortedReadText = "Recv failure: Connection was aborted";

    // BL-6494: verifying the server, curl 8.23.0 reads after a reset that follows the refusal alert has
    // discarded it; Curl, reading sooner, decrypts the alert and then asks how the connection ends.
    [TestMethod]
    public async Task ReadAsync_SchannelVerifiedRefusalAlertDecryptedThenTheServerReset_IsTheAbortedReceive()
    {
        var transport = new DiscardingOnResetConnection();
        transport.Reset();
        await using var scenario = await AlertScenario.ConnectAsync(transport, peerVerified: true);

        var failure = await Assert.ThrowsAsync<MissingCloseNotifyException>(() => scenario.ReadAsync());

        AssertAbortedReceiveWithCurlsVerboseLines(failure, scenario);
        // BL-7643: the HTTP handler words this socket error as the send's when it met it while uploading.
        Assert.IsNotNull(failure.ReadFailure);
    }

    // BL-7631: with nothing sent, as imaps before its greeting, curl 8.24.0 says the connection was reset, not aborted.
    [TestMethod]
    public async Task ReadAsync_SchannelVerifiedRefusalAlertThenResetWithNothingSent_IsTheResetReceive()
    {
        var transport = new DiscardingOnResetConnection();
        transport.Reset();
        await using var scenario = await AlertScenario.ConnectAsync(transport, peerVerified: true, sendsRequest: false);

        var failure = await Assert.ThrowsAsync<MissingCloseNotifyException>(() => scenario.ReadAsync());

        Assert.AreEqual("Recv failure: Connection was reset", failure.Message);
        CollectionAssert.AreEqual(new[] { "schannel: recv returned error 56" }, failure.VerboseLines.ToArray());
        Assert.IsEmpty(scenario.Events.Info);
    }

    // BL-7631: under -k curl is waiting when the alert comes, so with nothing sent it reads it and names it.
    [TestMethod]
    public async Task ReadAsync_SchannelInsecureTls12RefusalAlertWithNothingSent_IsTheDecryptFailureDespiteTheReset()
    {
        var transport = new DiscardingOnResetConnection();
        transport.Reset();
        await using var scenario = await AlertScenario.ConnectAsync(transport, peerVerified: false, readsAheadOverTls12: true, sendsRequest: false);

        var failure = await Assert.ThrowsAsync<MissingCloseNotifyException>(() => scenario.ReadAsync());

        Assert.Contains("SEC_E_DECRYPT_FAILURE", failure.Message);
    }

    // BL-7601: the handler that reports the failure writes its text under -v, so the connection must not write it too.
    private static void AssertAbortedReceiveWithCurlsVerboseLines(MissingCloseNotifyException failure, AlertScenario scenario)
    {
        Assert.AreEqual(AbortedReadText, failure.Message);
        CollectionAssert.AreEqual(new[] { "schannel: recv returned error 56" }, failure.VerboseLines.ToArray());
        Assert.IsEmpty(scenario.Events.Info);
    }

    // curl 8.24.0 (Schannel) with -k over TLS 1.2, against a server that closes with its alert: its request has met the reset
    // by the time it reads (BL-7601).
    [TestMethod]
    public async Task ReadAsync_SchannelInsecureTls12RefusalAlertAndTheReadAheadMetTheReset_IsTheAbortedReceive()
    {
        var transport = new DiscardingOnResetConnection();
        transport.Reset();
        await using var scenario = await AlertScenario.ConnectAsync(transport, peerVerified: false, readsAheadOverTls12: true);

        var failure = await Assert.ThrowsAsync<MissingCloseNotifyException>(() => scenario.ReadAsync());

        AssertAbortedReceiveWithCurlsVerboseLines(failure, scenario);
    }

    // The same, against a server that resets later, or not at all: curl has read the alert by then (BL-7389, BL-7601).
    [TestMethod]
    public async Task ReadAsync_SchannelInsecureTls12RefusalAlertAndNoResetYet_IsTheDecryptFailure()
    {
        await using var scenario = await AlertScenario.ConnectAsync(new DiscardingOnResetConnection(), peerVerified: false, readsAheadOverTls12: true);

        var failure = await Assert.ThrowsAsync<MissingCloseNotifyException>(() => scenario.ReadAsync());

        const string DecryptFailure = "schannel: failed to read data from server: SEC_E_DECRYPT_FAILURE (0x80090330) - The specified data could not be decrypted.";
        Assert.AreEqual(DecryptFailure, failure.Message);
        Assert.IsEmpty(failure.VerboseLines);
        CollectionAssert.AreEqual(new[] { DecryptFailure }, scenario.Events.Info);
    }

    [TestMethod]
    [DataRow(SocketError.ConnectionAborted, true)]
    [DataRow(SocketError.ConnectionReset, true)]
    [DataRow(SocketError.TimedOut, false)]
    public async Task HasReadAheadMetResetAsync_TheReadAheadFailed_IsWhetherItWasAReset(SocketError error, bool expected)
    {
        await using var stream = new ConnectionStream(new FailingConnection(new IOException("read", new SocketException((int)error))));
        stream.StartReadAhead();

        Assert.AreEqual(expected, await stream.HasReadAheadMetResetAsync(CancellationToken.None));
    }

    [TestMethod]
    public async Task HasReadAheadMetResetAsync_NoReadAheadOrOneStillWaiting_IsFalse()
    {
        await using var stream = new ConnectionStream(new DiscardingOnResetConnection());

        Assert.IsFalse(await stream.HasReadAheadMetResetAsync(CancellationToken.None));
        stream.StartReadAhead();
        Assert.IsFalse(await stream.HasReadAheadMetResetAsync(CancellationToken.None));
    }

    [TestMethod]
    [DataRow(new byte[] { 1 }, false, DisplayName = "bytes are waiting")]
    [DataRow(new byte[0], true, DisplayName = "the server closed, then its reset answered the request")]
    public async Task HasReadAheadMetResetAsync_TheResetCameAfterTheReadAheadsLastRead_IsTrueOnlyBehindTheEnd(byte[] lastRead, bool expected)
    {
        var connection = new DiscardingOnResetConnection();
        await using var stream = new ConnectionStream(connection);
        stream.StartReadAhead();
        connection.Deliver(lastRead);
        connection.Reset();

        Assert.AreEqual(expected, await stream.HasReadAheadMetResetAsync(CancellationToken.None));
    }

    [TestMethod]
    public async Task HasReadAheadMetResetAsync_TheServerClosedAndNoResetCame_IsFalse()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        await server.DisposeAsync();
        await using var stream = new ConnectionStream(new StreamConnection(client, null));
        stream.StartReadAhead();

        Assert.IsFalse(await stream.HasReadAheadMetResetAsync(CancellationToken.None));
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)] // The SslStream test server cannot speak TLS 1.3 on macOS (BL-1176).
    public async Task ReadAsync_SchannelVerifiedRefusalAlertDecryptedThenTheServerClosedGracefully_IsTheAlertsStatus()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        await server.DisposeAsync();
        await using var scenario = await AlertScenario.ConnectAsync(new StreamConnection(client, null), peerVerified: true);

        var failure = await Assert.ThrowsAsync<MissingCloseNotifyException>(() => scenario.ReadAsync());

        Assert.AreEqual(UntrustedRootReadText, failure.Message);
        CollectionAssert.AreEqual(new[] { UntrustedRootReadText }, scenario.Events.Info);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)] // The SslStream test server cannot speak TLS 1.3 on macOS (BL-1176).
    public async Task ReadAsync_SchannelInsecureRefusalAlertDecrypted_IsTheAlertsStatusWithoutWaitingForTheEnd()
    {
        var transport = new DiscardingOnResetConnection();
        transport.Reset();
        await using var scenario = await AlertScenario.ConnectAsync(transport, peerVerified: false);

        var failure = await Assert.ThrowsAsync<MissingCloseNotifyException>(() => scenario.ReadAsync());

        Assert.AreEqual(UntrustedRootReadText, failure.Message);
        CollectionAssert.AreEqual(new[] { UntrustedRootReadText }, scenario.Events.Info);
    }

    // Verifying the server, curl 8.24.0 (Schannel) ends with the send that met the reset, exit 55, and reads no more: the read the
    // HTTP handler makes for the reason of a failed send must then give none, which a plain IOException says (BL-7607).
    [TestMethod]
    [DataRow(true, false, DisplayName = "verified: the failed send stands")]
    [DataRow(false, true, DisplayName = "-k: the alert is named")]
    public async Task ReadAsync_RefusalAlertAfterAWriteThatMetTheReset_NamesTheAlertOnlyUnderInsecure(bool peerVerified, bool namesTheAlert)
    {
        await using var scenario = await AlertScenario.ConnectAsync(new DiscardingOnResetConnection(), peerVerified);
        await scenario.WriteToAResetSocketAsync();

        var failure = await Assert.ThrowsAsync<IOException>(() => scenario.ReadAsync());

        Assert.AreEqual(namesTheAlert, failure is MissingCloseNotifyException);
    }

    // The protocols word a failed send by its socket error, so the write must hand it on as it came.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task WriteAsync_TheServerResetTheSocket_PassesTheSocketErrorOn(bool matchesSchannelBuild)
    {
        await using var scenario = await AlertScenario.ConnectAsync(new DiscardingOnResetConnection(), peerVerified: true, matchesSchannelBuild: matchesSchannelBuild);

        var failure = await scenario.WriteToAResetSocketAsync();

        Assert.AreEqual("Send failure: Connection was reset", CurlSocketErrorText.SendFailure(failure, isWindows: true));
    }

    // A reset later than curl's request leaves curl the alert, so the wait for one is short (BL-7607).
    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)] // The SslStream test server cannot speak TLS 1.3 on macOS (BL-1176).
    public async Task ReadAsync_SchannelVerifiedRefusalAlertAndNoResetWithinTheWait_IsTheAlertsStatus()
    {
        var clock = new ManualTimeProvider();
        await using var scenario = await AlertScenario.ConnectAsync(new StallingConnection(), peerVerified: true, clock: clock);

        var read = scenario.ReadAsync();
        Assert.IsFalse(read.IsCompleted);
        clock.Advance((int)SslStreamConnection.AlertResetWait.TotalMilliseconds);
        var failure = await Assert.ThrowsAsync<MissingCloseNotifyException>(() => read);

        Assert.AreEqual(UntrustedRootReadText, failure.Message);
        Assert.IsLessThanOrEqualTo(20, SslStreamConnection.AlertResetWait.TotalMilliseconds);
    }

    [TestMethod]
    public void AlertIsLostToAFollowingReset_SchannelVerifiedCertificateRequestedOutsideATunnelAlertDecrypted_IsTrue() =>
        Assert.IsTrue(TlsFailureMessages.AlertIsLostToAFollowingReset(
            DecryptedUntrustedRootAlert(), matchesSchannelBuild: true, insideTlsTunnel: false, serverRequestedClientCertificate: true, peerVerified: true));

    [TestMethod]
    [DataRow(false, false, true, true)]
    [DataRow(true, true, true, true)]
    [DataRow(true, false, false, true)]
    [DataRow(true, false, true, false)]
    public void AlertIsLostToAFollowingReset_AnyConditionMissing_IsFalse(
        bool matchesSchannelBuild, bool insideTlsTunnel, bool serverRequestedClientCertificate, bool peerVerified) =>
        Assert.IsFalse(TlsFailureMessages.AlertIsLostToAFollowingReset(
            DecryptedUntrustedRootAlert(), matchesSchannelBuild, insideTlsTunnel, serverRequestedClientCertificate, peerVerified));

    [TestMethod]
    public void AlertIsLostToAFollowingReset_ReadEndedBySocketNotAnAlert_IsFalse() =>
        Assert.IsFalse(TlsFailureMessages.AlertIsLostToAFollowingReset(
            new IOException("read", new SocketException((int)SocketError.ConnectionReset)),
            matchesSchannelBuild: true, insideTlsTunnel: false, serverRequestedClientCertificate: true, peerVerified: true));

    [TestMethod]
    [DataRow(SocketError.ConnectionAborted)]
    [DataRow(SocketError.ConnectionReset)]
    public async Task EndsInResetAsync_TheReadIsAbortedOrReset_IsTrue(SocketError error)
    {
        await using var stream = new ConnectionStream(new FailingConnection(new IOException("read", new SocketException((int)error))));

        Assert.IsTrue(await stream.EndsInResetAsync(TimeSpan.FromSeconds(1), new ManualTimeProvider(), CancellationToken.None));
    }

    [TestMethod]
    public async Task EndsInResetAsync_TheConnectionClosedGracefully_IsFalse()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        await server.DisposeAsync();
        await using var stream = new ConnectionStream(new StreamConnection(client, null));

        Assert.IsFalse(await stream.EndsInResetAsync(TimeSpan.FromSeconds(1), new ManualTimeProvider(), CancellationToken.None));
    }

    [TestMethod]
    public async Task EndsInResetAsync_TheWaitPassesWithTheConnectionOpen_IsFalse()
    {
        var clock = new ManualTimeProvider();
        await using var stream = new ConnectionStream(new StallingConnection());

        var ends = stream.EndsInResetAsync(TimeSpan.FromMilliseconds(250), clock, CancellationToken.None).AsTask();
        clock.Advance(250);

        Assert.IsFalse(await ends);
    }

    [TestMethod]
    public async Task EndsInResetAsync_TheCallerCancels_ThrowsTheCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        await using var stream = new ConnectionStream(new StallingConnection());

        var ends = stream.EndsInResetAsync(TimeSpan.FromSeconds(1), new ManualTimeProvider(), cancellation.Token).AsTask();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => ends);
    }

    [TestMethod]
    public async Task EndsInResetAsync_TheReadFailsAnotherWay_ThrowsTheFailure()
    {
        await using var stream = new ConnectionStream(new FailingConnection(new IOException("read", new SocketException((int)SocketError.TimedOut))));

        await Assert.ThrowsAsync<IOException>(() => stream.EndsInResetAsync(TimeSpan.FromSeconds(1), new ManualTimeProvider(), CancellationToken.None).AsTask());
    }

    private static IOException DecryptedUntrustedRootAlert() =>
        new("read", new Win32Exception(unchecked((int)0x80090325), "The certificate chain was issued by an authority that is not trusted."));

    /// <summary>
    /// A finished TLS session whose next read fails as SslStream fails a read that decrypted the server's
    /// <c>unknown_ca</c> alert, over a transport that ends as the test chooses.
    /// </summary>
    internal sealed class AlertScenario(SslStreamConnection connection, AlertAfterHandshakeStream alertStream, SslStream serverStream, X509Certificate2 certificate, RecordingTransferEvents events) : IAsyncDisposable
    {
        public RecordingTransferEvents Events => events;

        public static async Task<AlertScenario> ConnectAsync(IConnection transport, bool peerVerified, bool readsAheadOverTls12 = false, bool overTls12 = false, ManualTimeProvider? clock = null, bool matchesSchannelBuild = true, bool sendsRequest = true)
        {
            using var key = RSA.Create(2048);
            var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var ephemeral = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
            var certificate = Curl.Testing.TestServerCertificateKeys.Persist(ephemeral);
            var (client, server) = InMemoryDuplexStream.CreatePair();
            var alertStream = new AlertAfterHandshakeStream(client);
            var sslStream = new SslStream(alertStream, false, (_, _, _, _) => true);
            var serverStream = new SslStream(server);
            var serverTask = serverStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate });
            await sslStream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = "localhost",
                EnabledSslProtocols = readsAheadOverTls12 || overTls12 ? SslProtocols.Tls12 : SslProtocols.None,
            });
            await serverTask;
            alertStream.FailReads = true;
            var events = new RecordingTransferEvents();
            var transportStream = new ConnectionStream(transport);
            if (readsAheadOverTls12)
            {
                transportStream.StartReadAhead();
            }

            var connection = new SslStreamConnection(sslStream, transportStream, transport, null, string.Empty, matchesOpenSslBuild: !matchesSchannelBuild)
            {
                TicketEvents = events,
                MatchesSchannelBuild = matchesSchannelBuild,
                ServerRequestedClientCertificate = static () => true,
                PeerVerified = peerVerified,
                Clock = clock ?? new ManualTimeProvider(),
            };
            if (sendsRequest)
            {
                await connection.WriteAsync(new byte[] { 1 }, CancellationToken.None);
            }

            return new AlertScenario(connection, alertStream, serverStream, certificate, events);
        }

        // The write fails as one on a socket the server reset does.
        public async Task<IOException> WriteToAResetSocketAsync(SocketError error = SocketError.ConnectionReset)
        {
            alertStream.WriteFailure = new IOException("write", new SocketException((int)error));
            return await Assert.ThrowsAsync<IOException>(() => connection.WriteAsync(new byte[] { 1 }, CancellationToken.None).AsTask());
        }

        public Task<int> ReadAsync() => connection.ReadAsync(new byte[16], CancellationToken.None).AsTask();

        public async ValueTask DisposeAsync()
        {
            await serverStream.DisposeAsync();
            certificate.Dispose();
        }
    }

    // Passes everything through until FailReads, then a read fails as a decrypted unknown_ca alert does.
    internal sealed class AlertAfterHandshakeStream(Stream inner) : Stream
    {
        public bool FailReads { get; set; }

        public IOException? WriteFailure { get; set; }

        public override bool CanRead => true;

        public override bool CanWrite => true;

        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            FailReads ? throw DecryptedUntrustedRootAlert() : inner.ReadAsync(buffer, cancellationToken);

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            WriteFailure is null ? inner.WriteAsync(buffer, cancellationToken) : throw WriteFailure;

        public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }

    private sealed class FailingConnection(IOException failure) : IConnection
    {
        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => ValueTask.FromException<int>(failure);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>
    /// A connection that models Windows' receive: bytes delivered while a read waits complete that read,
    /// bytes delivered with none waiting are held, and a reset discards the held bytes and fails every read.
    /// </summary>
    private sealed class DiscardingOnResetConnection : IConnection
    {
        private readonly Queue<byte[]> _held = new();
        private TaskCompletionSource<byte[]>? _waiting;
        private bool _reset;

        public bool ReadPending => _waiting is not null;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public void Deliver(byte[] bytes)
        {
            if (_waiting is { } waiting)
            {
                _waiting = null;
                waiting.SetResult(bytes);
                return;
            }

            _held.Enqueue(bytes);
        }

        public void Reset()
        {
            _reset = true;
            _held.Clear();
            var waiting = _waiting;
            _waiting = null;
            waiting?.SetException(Aborted());
        }

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (_reset)
            {
                throw Aborted();
            }

            var bytes = _held.Count > 0 ? _held.Dequeue() : await (_waiting = new TaskCompletionSource<byte[]>()).Task;
            bytes.CopyTo(buffer);
            return bytes.Length;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private static IOException Aborted() =>
            new("Unable to read data from the transport connection.", new SocketException((int)SocketError.ConnectionAborted));
    }
}
