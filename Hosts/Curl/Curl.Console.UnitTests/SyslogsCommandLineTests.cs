using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Curl.Conformance;
using Curl.Networking;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// <c>syslogs://</c> through the whole command line (BL-7398), with curl's own TLS against a collector in memory. The
/// collector records the text it reads and the content types of the TLS records curl wrote.
/// </summary>
[TestClass]
public sealed class SyslogsCommandLineTests
{
    private const string Url = "syslogs://localhost/?host=web1&time=2026-12-25T10:00:00Z";
    private const string Message = "48 <13>1 2026-12-25T10:00:00Z web1 curl - - - hello";
    private const byte Alert = 21;
    private const byte ApplicationData = 23;

    // A TLS 1.3 record holding an alert: 2 bytes of alert, 1 of content type and a 16-byte tag.
    private const int EncryptedAlertLength = 19;

    private static async Task<(int ExitCode, string Error, CollectorDialer Collector)> RunAsync(CollectorDialer collector, params string[] arguments)
    {
        using MemoryStream error = new();
        int exitCode = await InProcessCurl.RunAsync(
            ["-sS", "-d", "hello", .. arguments], Stream.Null, error, Stream.Null, collector, collector, new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"));
        await collector.Served;
        return (exitCode, Encoding.UTF8.GetString(error.ToArray()), collector);
    }

    [TestMethod]
    [DataRow("-k")]
    [DataRow("--insecure", "--syslog-transport", "udp")]
    public async Task RunAsync_Insecure_SendsTheFramedMessageAndThenCloseNotify(params string[] options)
    {
        using X509Certificate2 certificate = Certificate();

        (int exitCode, string error, CollectorDialer collector) = await RunAsync(new(certificate), [.. options, "--tls-max", "1.2", Url]);

        Assert.AreEqual(0, exitCode, error);
        Assert.AreEqual(Message, collector.Text);
        Assert.AreEqual(6514, collector.Port);

        // Under TLS 1.2 a record's content type is in clear text, so close_notify shows as the one alert, after the data.
        byte[] types = collector.RecordTypes();
        Assert.AreEqual(Alert, types[^1], string.Join(' ', types));
        Assert.AreEqual(ApplicationData, types[^2], string.Join(' ', types));
        Assert.HasCount(1, types.Where(type => type == Alert).ToArray());
    }

    [TestMethod]
    public async Task RunAsync_UntrustedCertificateUnderTls12_EndsWithExit60AndSendsNoApplicationData()
    {
        using X509Certificate2 certificate = Certificate();

        (int exitCode, string error, CollectorDialer collector) = await RunAsync(new(certificate), "--tls-max", "1.2", Url);

        Assert.AreEqual(60, exitCode, error);
        Assert.AreEqual(string.Empty, collector.Text);
        CollectionAssert.DoesNotContain(collector.RecordTypes(), ApplicationData, collector.Records());
    }

    // Under TLS 1.3 everything encrypted has the outer type of application data, curl's alert refusing the certificate
    // included (OpenSSL sends one, Schannel none), so such a record is told from a message by its length. macOS's server
    // side has no TLS 1.3.
    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)]
    public async Task RunAsync_UntrustedCertificateUnderTls13_EndsWithExit60AndSendsNothingLongerThanAnAlert()
    {
        using X509Certificate2 certificate = Certificate();

        (int exitCode, string error, CollectorDialer collector) = await RunAsync(new(certificate), "--tlsv1.3", Url);

        Assert.AreEqual(60, exitCode, error);
        Assert.AreEqual(string.Empty, collector.Text);
        int[] encrypted = collector.LengthsOfType(ApplicationData);
        Assert.IsLessThanOrEqualTo(1, encrypted.Length, collector.Records());
        Assert.IsTrue(encrypted.All(length => length == EncryptedAlertLength), collector.Records());
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)]
    public async Task RunAsync_InsecureUnderTls13_SendsTheMessageAndThenARecordAsLongAsAnAlert()
    {
        using X509Certificate2 certificate = Certificate();

        (int exitCode, string error, CollectorDialer collector) = await RunAsync(new(certificate), "-k", "--tlsv1.3", Url);

        Assert.AreEqual(0, exitCode, error);
        Assert.AreEqual(Message, collector.Text);
        int[] encrypted = collector.LengthsOfType(ApplicationData);
        Assert.AreEqual(EncryptedAlertLength, encrypted[^1], collector.Records());
        Assert.IsGreaterThan(Message.Length, encrypted[^2], collector.Records());
    }

    // A collector that takes the connection and never answers the ClientHello: --connect-timeout covers the handshake.
    [TestMethod]
    public async Task RunAsync_HandshakeNeverAnswered_EndsWithExit28AtTheConnectTimeout()
    {
        using X509Certificate2 certificate = Certificate();
        CollectorDialer collector = new(certificate, isSilent: true);

        (int exitCode, string error, _) = await RunAsync(collector, "--connect-timeout", "1", "-m", "60", Url);

        Assert.AreEqual(28, exitCode, error);
        Assert.Contains("timed out after", error);
    }

    // Under TLS 1.3 the collector judges the client after curl's handshake has ended, so only reading finds the refusal.
    // Windows only: on Linux this in-memory SslStream server refuses without an alert reaching curl (measured on CI, exit 0).
    // The alert's path is pinned everywhere by SyslogTlsTransportTests.
    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task RunAsync_CollectorRejectsTheClientUnderTls13_DoesNotEndWithExit0()
    {
        using X509Certificate2 certificate = Certificate();

        (int exitCode, string error, CollectorDialer collector) =
            await RunAsync(new(certificate, asksForClientCertificate: true, rejectsTheClient: true), "-k", "--tlsv1.3", Url);

        Assert.AreEqual(56, exitCode, error);
        Assert.AreEqual(string.Empty, collector.Text);
    }

    [TestMethod]
    public async Task RunAsync_CertificateTrustedByCacert_Sends()
    {
        using X509Certificate2 certificate = Certificate();
        string directory = Directory.CreateTempSubdirectory("curl-bl7398-").FullName;
        try
        {
            string authorities = Path.Combine(directory, "ca.pem");
            await File.WriteAllTextAsync(authorities, certificate.ExportCertificatePem());

            (int exitCode, string error, CollectorDialer collector) = await RunAsync(new(certificate), "--cacert", authorities, Url);

            Assert.AreEqual(0, exitCode, error);
            Assert.AreEqual(Message, collector.Text);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public Task RunAsync_ServerAsksForAClientCertificate_PresentsTheOneFromCertAndKey() =>
        AssertPresentsTheClientCertificateAsync(async (client, clientKey, directory) =>
        {
            string certificateFile = Path.Combine(directory, "client.pem");
            string keyFile = Path.Combine(directory, "client.key");
            await File.WriteAllTextAsync(certificateFile, client.ExportCertificatePem());
            await File.WriteAllTextAsync(keyFile, clientKey.ExportPkcs8PrivateKeyPem());
            return ["--cert", certificateFile, "--key", keyFile];
        });

    // Curl's Windows build reads a client certificate as Schannel curl does: a PEM file is refused, a PKCS#12 one is read.
    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public Task RunAsync_ServerAsksForAClientCertificate_PresentsTheOneFromAPkcs12File() =>
        AssertPresentsTheClientCertificateAsync(async (client, _, directory) =>
        {
            string certificateFile = Path.Combine(directory, "client.p12");
            await File.WriteAllBytesAsync(certificateFile, client.Export(X509ContentType.Pkcs12, "secret"));
            return ["--cert-type", "P12", "--cert", certificateFile + ":secret"];
        });

    private static async Task AssertPresentsTheClientCertificateAsync(Func<X509Certificate2, RSA, string, Task<string[]>> certificateOptions)
    {
        using X509Certificate2 certificate = Certificate();
        using RSA clientKey = RSA.Create(2048);
        CertificateRequest request = new("CN=syslog-client", clientKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using X509Certificate2 client = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        string directory = Directory.CreateTempSubdirectory("curl-bl7398-").FullName;
        try
        {
            string[] options = await certificateOptions(client, clientKey, directory);

            (int exitCode, string error, CollectorDialer collector) =
                await RunAsync(new(certificate, asksForClientCertificate: true), ["-k", .. options, Url]);

            Assert.AreEqual(0, exitCode, error);
            Assert.AreEqual(Message, collector.Text);
            Assert.AreEqual("CN=syslog-client", collector.ClientSubject);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static X509Certificate2 Certificate()
    {
        using RSA key = RSA.Create(2048);
        CertificateRequest request = new("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        SubjectAlternativeNameBuilder names = new();
        names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());
        using X509Certificate2 created = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return TestServerCertificateKeys.Persist(created);
    }

    private sealed class CollectorDialer(X509Certificate2 certificate, bool asksForClientCertificate = false, bool rejectsTheClient = false, bool isSilent = false) : ITcpDialer, IDnsResolver
    {
        private readonly MemoryStream written = new();

        public Task Served { get; private set; } = Task.CompletedTask;

        public string Text { get; private set; } = string.Empty;

        public string? ClientSubject { get; private set; }

        public string HandshakeFailure { get; private set; } = "none";

        public int Port { get; private set; }

        public byte[] RecordTypes() => [.. ReadRecords().Select(record => record.Type)];

        public int[] LengthsOfType(byte type) => [.. ReadRecords().Where(record => record.Type == type).Select(record => record.Length)];

        public string Records() => "records (type:length): " + string.Join(' ', ReadRecords().Select(record => $"{record.Type}:{record.Length}")) + "; server: " + HandshakeFailure;

        private List<(byte Type, int Length)> ReadRecords()
        {
            byte[] bytes = written.ToArray();
            List<(byte, int)> records = [];
            for (int at = 0; at + 5 <= bytes.Length; at += 5 + (bytes[at + 3] << 8) + bytes[at + 4])
            {
                records.Add((bytes[at], (bytes[at + 3] << 8) + bytes[at + 4]));
            }

            return records;
        }

        public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<IPAddress>>([IPAddress.Loopback]);

        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
        {
            Port = endPoint.Port;
            (InMemoryDuplexStream client, InMemoryDuplexStream server) = InMemoryDuplexStream.CreatePair();
            Served = isSilent ? Task.CompletedTask : Task.Run(() => ServeAsync(server), CancellationToken.None);
            IPEndPoint localEndPoint = new(IPAddress.Loopback, 50000);
            return ValueTask.FromResult(new DialedTcpConnection(new StreamConnection(new CopyingStream(client, written), endPoint, localEndPoint), localEndPoint));
        }

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No Unix socket is dialled.");

        private async Task ServeAsync(InMemoryDuplexStream transport)
        {
            await using SslStream tls = new(new CopyingStream(transport, new MemoryStream()));
            using MemoryStream read = new();
            try
            {
                await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
                {
                    ServerCertificate = certificate,
                    ClientCertificateRequired = asksForClientCertificate,
                    RemoteCertificateValidationCallback = (_, client, _, _) =>
                    {
                        ClientSubject = client?.Subject;
                        return !rejectsTheClient;
                    },
                });
                await tls.CopyToAsync(read);
            }
            catch (Exception failure) when (failure is IOException or System.Security.Authentication.AuthenticationException)
            {
                // curl refused the certificate and closed.
                HandshakeFailure = failure.GetBaseException().Message;
            }

            Text = Encoding.UTF8.GetString(read.ToArray());
        }
    }

    /// <summary>Passes a connection's bytes through, keeping a copy of those written.</summary>
    private sealed class CopyingStream(Stream inner, MemoryStream written) : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            inner.ReadAsync(buffer, cancellationToken);

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            written.Write(buffer.Span);
            return inner.WriteAsync(buffer, cancellationToken);
        }

        public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        // SslStream sends the alert that refuses a client with a synchronous write; the pipe takes it at once.
        public override void Write(byte[] buffer, int offset, int count) => WriteAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();

        public override void Flush() => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
