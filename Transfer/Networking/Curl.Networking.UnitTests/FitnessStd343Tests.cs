using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// Pins STD-343, measured with System32 curl 8.23.0 (Schannel) <c>-v</c> against
/// <c>openssl s_server -www</c> over TLS 1.2 (with <c>-k</c>, and with <c>--cacert</c> on the path
/// that checks revocation): the server's <c>close_notify</c> is reported as
/// <c>schannel: server close notification received (close_notify)</c>, and the read that returns 0
/// then writes <c>schannel: server indicated shutdown in a prior call</c> and <c>{ [0 bytes data]</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd343Tests
{
    private const string CertificateHost = "localhost";

    private const string ShutdownLine = "schannel: server indicated shutdown in a prior call";

    private static readonly IPEndPoint ServerEndPoint = new(IPAddress.Loopback, 443);

    private static X509Certificate2 s_serverCertificate = null!;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [ClassInitialize]
    public static void CreateCertificate(TestContext context)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={CertificateHost}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(CertificateHost);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], critical: false));
        using var ephemeral = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        s_serverCertificate = TestServerCertificateKeys.Persist(ephemeral);
    }

    [ClassCleanup]
    public static void DisposeCertificate() => s_serverCertificate.Dispose();

    [TestMethod]
    public void ReportCloseNotifyAlert_Tls12ResponseThenAlertRecord_ReportsOneReceivedCloseNotify()
    {
        var detector = Tls12DetectorAfterHandshake(Record(0x17, 1049), Record(0x15, 26));
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("records after the handshake", "application data 1049 bytes, alert 26 bytes");

        detector.ReportCloseNotifyAlert(events);
        detector.ReportCloseNotifyAlert(events);

        Diagnostics.Act("TLS messages reported", events.TlsMessages.Count);
        Diagnostics.Assert("TLS messages reported", 1, events.TlsMessages.Count);
        Assert.HasCount(1, events.TlsMessages);
        Assert.AreEqual(Curl.Protocol.Abstractions.TlsContentType.Alert, events.TlsMessages[0].ContentType);
        Assert.IsFalse(events.TlsMessages[0].Sent);
        Assert.IsTrue(detector.CloseNotifyFollows);
    }

    [TestMethod]
    public void ReportCloseNotifyAlert_AlertRecordSplitAcrossReads_ReportsOnceItIsWhole()
    {
        var detector = Tls12DetectorAfterHandshake();
        var events = new RecordingTransferEvents();
        var alert = Record(0x15, 26);
        Diagnostics.Arrange("alert record delivered", "header and 3 body bytes, then the rest");

        detector.ObserveReceived(alert.AsSpan(0, 8));
        detector.ReportCloseNotifyAlert(events);
        var reportedBeforeItIsWhole = events.TlsMessages.Count;
        detector.ObserveReceived(alert.AsSpan(8));
        detector.ReportCloseNotifyAlert(events);

        Diagnostics.Act("reported before the record is whole", reportedBeforeItIsWhole);
        Diagnostics.Act("reported after", events.TlsMessages.Count);
        Assert.AreEqual(0, reportedBeforeItIsWhole);
        Assert.HasCount(1, events.TlsMessages);
    }

    [TestMethod]
    public void ReportCloseNotifyAlert_Tls12DataOnly_ReportsNothingAndKeepsObserving()
    {
        var detector = Tls12DetectorAfterHandshake(Record(0x17, 100));
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("records after the handshake", "application data only");

        detector.ReportTicketRecords(83, events);
        detector.ReportCloseNotifyAlert(events);
        detector.ObserveReceived(Record(0x15, 26));
        detector.ReportCloseNotifyAlert(events);

        Diagnostics.Act("TLS messages reported", events.TlsMessages.Count);
        Assert.HasCount(1, events.TlsMessages, "Reading plaintext stopped a TLS 1.2 watch for the alert that came after it.");
    }

    [TestMethod]
    public void ReportCloseNotifyAlert_AlertBeforeTheHandshakeCompleted_ReportsNothing()
    {
        var detector = new SessionTicketRecordDetector();
        detector.WatchAlertRecordsOnly();
        detector.ObserveReceived(Record(0x15, 2));
        detector.MarkHandshakeComplete();
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("alert record", "received before the handshake completed");

        detector.ReportCloseNotifyAlert(events);

        Diagnostics.Act("TLS messages reported", events.TlsMessages.Count);
        Assert.IsEmpty(events.TlsMessages);
    }

    [TestMethod]
    public void ReportCloseNotifyAlert_WatchingTickets_ReportsNothing()
    {
        var detector = new SessionTicketRecordDetector();
        detector.MarkHandshakeComplete();
        detector.ObserveReceived(Record(0x15, 26));
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("detector", "watching TLS 1.3 tickets, shown a record typed as an alert");

        detector.ReportCloseNotifyAlert(events);

        Diagnostics.Act("TLS messages reported", events.TlsMessages.Count);
        Assert.IsEmpty(events.TlsMessages);
    }

    [TestMethod]
    public void FollowTicketRecordsAfterHandshake_Tls12_KeepsTheDetectorWatchingAlertRecords()
    {
        var detector = new SessionTicketRecordDetector();
        var transport = new ConnectionStream(new StreamConnection(new MemoryStream(), ServerEndPoint)) { TicketRecords = detector };
        Diagnostics.Arrange("negotiated protocol", SslProtocols.Tls12);

        var followed = SslStreamTlsProvider.FollowTicketRecordsAfterHandshake(transport, SslProtocols.Tls12);
        followed!.ObserveReceived(Record(0x15, 26));
        var events = new RecordingTransferEvents();
        followed.ReportCloseNotifyAlert(events);

        Diagnostics.Act("same detector returned", ReferenceEquals(detector, followed));
        Diagnostics.Act("TLS messages reported", events.TlsMessages.Count);
        Assert.AreSame(detector, followed);
        Assert.HasCount(1, events.TlsMessages);
    }

    [TestMethod]
    public void ReportShutdownAfterCloseNotify_ZeroReadWhoseCloseNotifyWasNotSeenBefore_ReportsTheCloseNotificationFirst()
    {
        var detector = new SessionTicketRecordDetector();
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("detector", "no alert record seen");

        SslStreamConnection.ReportShutdownAfterCloseNotify(0, bufferIsEmpty: false, detector, events);

        Diagnostics.Act("TLS messages reported", events.TlsMessages.Count);
        Diagnostics.Act("info lines", string.Join("|", events.Info));
        Assert.HasCount(1, events.TlsMessages);
        CollectionAssert.AreEqual(new[] { ShutdownLine }, events.Info);
    }

    [TestMethod]
    public void ReportShutdownAfterCloseNotify_ZeroReadAfterTheAlertWasReported_ReportsTheCloseNotificationOnlyOnce()
    {
        var detector = Tls12DetectorAfterHandshake(Record(0x15, 26));
        var events = new RecordingTransferEvents();
        detector.ReportCloseNotifyAlert(events);
        Diagnostics.Arrange("detector", "alert already reported at the read that took it in");

        SslStreamConnection.ReportShutdownAfterCloseNotify(0, bufferIsEmpty: false, detector, events);

        Diagnostics.Act("TLS messages reported", events.TlsMessages.Count);
        Assert.HasCount(1, events.TlsMessages);
        CollectionAssert.AreEqual(new[] { ShutdownLine }, events.Info);
    }

    [TestMethod]
    public async Task ReadAsync_HandBuiltTls12ReadingToTheServersCloseNotify_ReportsTheThreeSchannelLines()
    {
        var events = new RecordingTransferEvents();
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            var sslStream = new SslStream(server, leaveInnerStreamOpen: true);
            await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = s_serverCertificate,
                EnabledSslProtocols = SslProtocols.Tls12,
            });
            await sslStream.WriteAsync(Encoding.ASCII.GetBytes("hello"));
            await sslStream.ShutdownAsync();
        });
        var provider = new HandBuiltTlsProvider(
            new TlsClientOptions(Insecure: true, MaximumVersion: TlsVersion.Tls12), true, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance);
        Diagnostics.Arrange("server", "TLS 1.2 writes 'hello', then close_notify");
        var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, events, CancellationToken.None);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await serverTask;

        var buffer = new byte[16];
        int first = await result.Connection!.ReadAsync(buffer, CancellationToken.None);
        var messagesAfterData = events.TlsMessages.Count;
        int last = await result.Connection.ReadAsync(buffer, CancellationToken.None);
        int afterwards = await result.Connection.ReadAsync(buffer, CancellationToken.None);
        await result.Connection.DisposeAsync();

        Diagnostics.Act("bytes read", $"{first}, {last}, {afterwards}");
        Diagnostics.Act("info lines", string.Join("|", events.Info));
        Assert.AreEqual(5, first);
        Assert.AreEqual(0, messagesAfterData);
        Assert.AreEqual(0, last);
        Assert.AreEqual(0, afterwards);
        Assert.HasCount(1, events.TlsMessages, "The close_notify was not reported once, as a received alert.");
        Assert.AreEqual(Curl.Protocol.Abstractions.TlsContentType.Alert, events.TlsMessages[0].ContentType);
        Assert.AreEqual(1, events.Info.Count(line => line == ShutdownLine), "The shutdown line was not written once.");
    }

    [TestMethod]
    [DataRow(false, SslProtocols.Tls12, DisplayName = "TLS 1.2, the close_notify follows the data")]
    [DataRow(true, SslProtocols.Tls12, DisplayName = "TLS 1.2, more data follows the first data")]
    public Task ReadAsync_HandBuiltTransportHoldsMoreAfterTheData_ReportsTheCloseNotifyWithTheDataRead(bool dataFollows, SslProtocols protocol) =>
        AssertCloseNotifyReportedWithTheDataReadAsync(dataFollows, protocol);

    // The in-process SslStream server cannot negotiate TLS 1.3 on macOS (BL-6598), as in HandBuiltTlsConnectionClearTlsTests.
    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)]
    public Task ReadAsync_HandBuiltTls13TransportHoldsMoreAfterTheData_ReportsTheCloseNotifyWithTheDataRead() =>
        AssertCloseNotifyReportedWithTheDataReadAsync(false, SslProtocols.Tls13);

    private async Task AssertCloseNotifyReportedWithTheDataReadAsync(bool dataFollows, SslProtocols protocol)
    {
        var events = new RecordingTransferEvents();
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            var sslStream = new SslStream(server, leaveInnerStreamOpen: true);
            await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = s_serverCertificate,
                EnabledSslProtocols = protocol,
            });
            await sslStream.WriteAsync(Encoding.ASCII.GetBytes("he"));
            if (dataFollows)
            {
                await sslStream.WriteAsync(Encoding.ASCII.GetBytes("llo"));
            }
            await sslStream.ShutdownAsync();
        });
        var provider = new HandBuiltTlsProvider(
            new TlsClientOptions(Insecure: true, MaximumVersion: protocol == SslProtocols.Tls13 ? TlsVersion.Tls13 : TlsVersion.Tls12), true, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance)
        {
            HasUnreadTransportBytes = _ => true,
        };
        Diagnostics.Arrange("server", $"{protocol} writes 'he', {(dataFollows ? "'llo'," : "nothing more,")} then close_notify; the transport holds bytes after each read");
        var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, events, CancellationToken.None);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await serverTask;

        var buffer = new byte[16];
        int first = await result.Connection!.ReadAsync(buffer, CancellationToken.None);
        var messagesAfterFirstRead = AlertsReceived(events);
        int second = await result.Connection.ReadAsync(buffer, CancellationToken.None);
        int last = dataFollows ? await result.Connection.ReadAsync(buffer, CancellationToken.None) : second;
        await result.Connection.DisposeAsync();

        Diagnostics.Act("reads", $"{first}, {second}, {last}; alerts after the first read {messagesAfterFirstRead}");
        Assert.AreEqual(2, first);
        Assert.AreEqual(dataFollows ? 0 : 1, messagesAfterFirstRead, "close_notify must be reported with the first read only when the alert follows the data.");
        Assert.AreEqual(0, last);
        var alertIndex = events.TlsMessages.ToList().FindIndex(message => message.ContentType == Curl.Protocol.Abstractions.TlsContentType.Alert && !message.Sent);
        Assert.AreEqual(events.TlsMessages.Count - 1, alertIndex, "The close_notify must follow every session ticket the same read took in (STD-343).");
        Assert.AreEqual(1, AlertsReceived(events), "The close_notify was not reported once.");
        Assert.AreEqual(1, events.Info.Count(line => line == ShutdownLine), "The shutdown line was not written once.");
    }

    // The QUIC receive loop cancels a read of a tunnel whenever one of its timers is due (BL-7336).
    [TestMethod]
    public async Task ReadAsync_HandBuiltCancelledWhileTakingInTheNextRecord_ReturnsTheDataAlreadyRead()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            var sslStream = new SslStream(server, leaveInnerStreamOpen: true);
            await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = s_serverCertificate, EnabledSslProtocols = SslProtocols.Tls12 });
            await sslStream.WriteAsync(Encoding.ASCII.GetBytes("hello"));
        });
        var provider = new HandBuiltTlsProvider(
            new TlsClientOptions(Insecure: true, MaximumVersion: TlsVersion.Tls12), true, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance)
        {
            HasUnreadTransportBytes = _ => true,
        };
        var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, new RecordingTransferEvents(), CancellationToken.None);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await serverTask;

        var buffer = new byte[16];
        using var cancelling = new CancellationTokenSource();
        Task<int> read = result.Connection!.ReadAsync(buffer, cancelling.Token).AsTask();
        await cancelling.CancelAsync();
        int count = await read;
        await result.Connection.DisposeAsync();

        Diagnostics.Act("bytes read", count);
        Assert.AreEqual("hello", Encoding.ASCII.GetString(buffer, 0, count));
    }

    [TestMethod]
    public async Task ReadAsync_HandBuiltTls12OpenSslBuild_ReportsTheOpenSslCloseNotifyAndNoSchannelLines()
    {
        var events = new RecordingTransferEvents();
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            var sslStream = new SslStream(server, leaveInnerStreamOpen: true);
            await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = s_serverCertificate,
                EnabledSslProtocols = SslProtocols.Tls12,
            });
            await sslStream.ShutdownAsync();
        });
        var provider = new HandBuiltTlsProvider(
            new TlsClientOptions(Insecure: true, MaximumVersion: TlsVersion.Tls12), false, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance);
        Diagnostics.Arrange("build", "OpenSSL");
        var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, events, CancellationToken.None);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await serverTask;

        int read = await result.Connection!.ReadAsync(new byte[16], CancellationToken.None);
        await result.Connection.DisposeAsync();

        Diagnostics.Act("bytes read", read);
        Assert.AreEqual(0, read);
        var alerts = events.TlsMessages.Where(message => message.ContentType == Curl.Protocol.Abstractions.TlsContentType.Alert && !message.Sent).ToList();
        Assert.HasCount(1, alerts, "The OpenSSL build prints its close notify line (STD-401) once, as TLSv1.2.");
        Assert.AreEqual(0x0303, alerts[0].ProtocolVersion);
        CollectionAssert.AreEqual(new byte[] { 1, 0 }, alerts[0].Bytes.ToArray());
        Assert.DoesNotContain(ShutdownLine, events.Info);
    }

    [TestMethod]
    public void CountsTicketsAtFirstPlaintext_WatchingTicketsUntilCounted_IsTrueOnlyBeforeTheCount()
    {
        var detector = new SessionTicketRecordDetector();
        detector.MarkHandshakeComplete();
        var alertOnly = Tls12DetectorAfterHandshake();
        Diagnostics.Arrange("detectors", "one watching TLS 1.3 tickets, one watching TLS 1.2 alerts");

        var beforeCount = detector.CountsTicketsAtFirstPlaintext;
        detector.ObserveReceived(Record(0x17, 22));
        detector.CountTicketRecords(5);

        Diagnostics.Act("before, after the count, alert watch", $"{beforeCount}, {detector.CountsTicketsAtFirstPlaintext}, {alertOnly.CountsTicketsAtFirstPlaintext}");
        Assert.IsTrue(beforeCount);
        Assert.IsFalse(detector.CountsTicketsAtFirstPlaintext);
        Assert.IsFalse(alertOnly.CountsTicketsAtFirstPlaintext);
    }

    [TestMethod]
    public async Task PeekReadAheadBytesAsync_ReadAheadHoldsBytes_ReturnsThemUpToTheLimitAndLeavesThemToBeRead()
    {
        byte[] sent = [1, 2, 3, 4, 5, 6];
        var transport = new ConnectionStream(new StreamConnection(new MemoryStream(sent), ServerEndPoint));
        var none = await transport.PeekReadAheadBytesAsync(4);
        transport.StartReadAhead();
        var taken = await transport.ReadAsync(new byte[1]);
        Diagnostics.Arrange("read-ahead", "6 bytes read, the first taken by a read");

        var peeked = await transport.PeekReadAheadBytesAsync(4);
        var all = await transport.PeekReadAheadBytesAsync(64);
        var rest = new byte[8];
        var read = await transport.ReadAsync(rest);

        Diagnostics.Act("peeked, all, read", $"{Convert.ToHexString(peeked.Span)}, {Convert.ToHexString(all.Span)}, {read}");
        Assert.AreEqual(1, taken);
        Assert.AreEqual(0, none.Length);
        CollectionAssert.AreEqual(new byte[] { 2, 3, 4, 5 }, peeked.ToArray());
        CollectionAssert.AreEqual(new byte[] { 2, 3, 4, 5, 6 }, all.ToArray());
        Assert.AreEqual(5, read, "Peeking took bytes the read should have had.");
    }

    // System32 curl 8.23.0 -k -v against openssl s_server -www -tls1_3 (10 of 10 runs, STD-343, BL-6679) writes the
    // close_notify line before the response head, even when SslStream's read stopped before the alert's record.
    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)]
    [DataRow(true, false, false, DisplayName = "the socket holds the alert record")]
    [DataRow(false, false, false, DisplayName = "the socket holds nothing")]
    [DataRow(true, true, false, DisplayName = "a read-ahead is reading, the alert not yet sent")]
    [DataRow(false, true, true, DisplayName = "a read-ahead has read the alert")]
    public async Task ReadAsync_SslStreamTls13AlertNotYetReadAtTheFirstRead_ReportsTheCloseNotifyWithTheDataRead(bool alertWaits, bool readsAhead, bool alertSentFirst)
    {
        var events = new RecordingTransferEvents();
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var firstReadDone = new TaskCompletionSource();
        var serverStream = new SslStream(server, leaveInnerStreamOpen: true);
        var serverTask = Task.Run(async () =>
        {
            await serverStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = s_serverCertificate,
                EnabledSslProtocols = SslProtocols.Tls13,
            });
            await serverStream.WriteAsync(Encoding.ASCII.GetBytes("hello"));
            if (!alertSentFirst)
            {
                await firstReadDone.Task;
            }

            await serverStream.ShutdownAsync();
        });
        var plaintext = new StreamConnection(client, ServerEndPoint);
        var detector = new SessionTicketRecordDetector();
        var transport = new ConnectionStream(plaintext) { TicketRecords = detector };
        var sslStream = new SslStream(transport, leaveInnerStreamOpen: true, (_, _, _, _) => true);
        await sslStream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = CertificateHost, EnabledSslProtocols = SslProtocols.Tls13 });
        detector.MarkHandshakeComplete();
        if (readsAhead)
        {
            transport.StartReadAhead();
        }

        var peeks = 0;
        await using var connection = new SslStreamConnection(sslStream, transport, plaintext, null, "missing", matchesOpenSslBuild: false)
        {
            TicketRecords = detector,
            TicketEvents = events,
            PeekUnreadTransportBytes = _ =>
            {
                peeks++;
                return alertWaits ? Record(0x17, 19) : ReadOnlyMemory<byte>.Empty;
            },
        };
        Diagnostics.Arrange("server", $"TLS 1.3 writes 'hello'; alert record waiting {alertWaits}; read-ahead {readsAhead}; alert sent first {alertSentFirst}");
        if (alertSentFirst)
        {
            await serverTask;
            await WaitUntilTheReadAheadHoldsTheAlertAsync(transport);
        }

        var buffer = new byte[16];
        var first = await connection.ReadAsync(buffer, CancellationToken.None);
        var alertsAfterFirstRead = AlertsReceived(events);
        firstReadDone.SetResult();
        await serverTask;
        var last = await connection.ReadAsync(buffer, CancellationToken.None);

        Diagnostics.Act("reads, alerts after the first, socket peeks", $"{first}, {last}, {alertsAfterFirstRead}, {peeks}");
        Assert.AreEqual(5, first);
        Assert.AreEqual(0, last);
        Assert.AreEqual((alertWaits && !readsAhead) || alertSentFirst ? 1 : 0, alertsAfterFirstRead, "close_notify must be reported with the data read exactly when its record waits unread.");
        Assert.AreEqual(readsAhead ? 0 : 1, peeks, "The socket must be peeked once, and not while a read-ahead holds what it held.");
        Assert.AreEqual(1, AlertsReceived(events), "The close_notify was not reported once.");
        Assert.AreEqual(1, events.Info.Count(line => line == ShutdownLine), "The shutdown line was not written once.");
    }

    // The read-ahead's posted read completes on the thread pool; the alert record (a 24-byte TLS 1.3 record) is in
    // hand once the bytes it holds end with one. Yields only: no clock is waited on.
    private static async Task WaitUntilTheReadAheadHoldsTheAlertAsync(ConnectionStream transport)
    {
        byte[] alertHeader = [0x17, 0x03, 0x03, 0x00, 0x13];
        for (var attempt = 0; attempt < 100_000; attempt++)
        {
            var held = await transport.PeekReadAheadBytesAsync(ConnectionStream.ReadAheadLimit);
            if (held.Length >= 24 && held.Span[^24..^19].SequenceEqual(alertHeader))
            {
                return;
            }

            await Task.Yield();
        }

        Assert.Fail("The read-ahead never took the server's close_notify in.");
    }

    private static int AlertsReceived(RecordingTransferEvents events) =>
        events.TlsMessages.Count(message => message.ContentType == Curl.Protocol.Abstractions.TlsContentType.Alert && !message.Sent);

    private static SessionTicketRecordDetector Tls12DetectorAfterHandshake(params byte[][] records)
    {
        var detector = new SessionTicketRecordDetector();
        detector.WatchAlertRecordsOnly();
        detector.MarkHandshakeComplete();
        foreach (var record in records)
        {
            detector.ObserveReceived(record);
        }

        return detector;
    }

    // A record of the given type (legacy version 3.3) whose body of the given length is zeroes.
    private static byte[] Record(byte type, int bodyLength) =>
        [type, 0x03, 0x03, (byte)(bodyLength >> 8), (byte)bodyLength, .. new byte[bodyLength]];
}
