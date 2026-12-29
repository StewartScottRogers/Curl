using System.Collections.Concurrent;
using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Curl.Conformance;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Networking;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that no transfer of an option group with a certificate check runs on a connection an earlier group secured in
/// place without that check (BL-7062, ADR-1715). FTP keeps such a connection, so the check judges it before it is
/// reused, and a group whose TLS options differ never takes it (BL-7098); SMTP, IMAP and POP3 never keep one, so each of their transfers has a handshake of its own to check.
/// </summary>
[TestClass]
public sealed class ReusedStartTlsCertificateCheckTests
{
    private const int ControlPort = 18431;

    private const string MldsaRefusal = "curl: (60) --mldsa-verify: the server's certificate is not signed with ML-DSA (RFC 9881)";

    private static readonly ExtensionOption CheckOption = new("test-check", ExtensionOptionArgument.None, "Test check");

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();

    private string StandardErrorText => Encoding.UTF8.GetString(standardError.ToArray());

    [TestMethod]
    [DataRow("ftp", "--ssl-reqd", "RETR")]
    [DataRow("ftp", "--ftp-ssl-control", "RETR")]
    [DataRow("smtp", "--ssl-reqd", "HELP")]
    [DataRow("imap", "--ssl-reqd", "LIST")]
    [DataRow("pop3", "--ssl-reqd", "LIST")]
    public async Task RunAsync_SecondGroupsCheckRefusesTheServer_ExitsSixtyAndSendsItNothing(string scheme, string tlsOption, string transferCommand)
    {
        using X509Certificate2 certificate = TestCertificate();
        StartTlsServer server = new(scheme, certificate);

        int exitCode = await RunAsync(server, ["-sS", "-k", "-m", "60", tlsOption, UrlOf(scheme), "--next", "-sS", "-k", "-m", "60", tlsOption, "--mldsa-verify", UrlOf(scheme)]);

        Assert.AreEqual(60, exitCode, StandardErrorText + server.Failures);
        StringAssert.Contains(StandardErrorText, MldsaRefusal);
        CollectionAssert.AreEqual(new[] { 1, 0 }, server.CountOverTls(transferCommand), "only the group without the check ran its transfer");
        Assert.IsEmpty(server.CommandsOverTls[1], "the refused server was sent nothing");
    }

    [TestMethod]
    [DataRow("ftp", 1)]
    [DataRow("smtp", 2)]
    [DataRow("imap", 2)]
    [DataRow("pop3", 2)]
    public async Task RunAsync_TwoUrlsWithoutACheck_ReuseTheSecuredConnectionOnlyOverFtp(string scheme, int connections)
    {
        using X509Certificate2 certificate = TestCertificate();
        StartTlsServer server = new(scheme, certificate);

        int exitCode = await RunAsync(server, ["-sS", "-k", "-m", "60", "--ssl-reqd", UrlOf(scheme), UrlOf(scheme)]);

        Assert.AreEqual(0, exitCode, StandardErrorText + server.Failures);
        Assert.HasCount(connections, server.CommandsOverTls);
    }

    [TestMethod]
    public async Task RunAsync_SecondGroupsCheckLetsTheKeptConnectionStand_ReusesItAndChecksItOnTheControlPort()
    {
        using X509Certificate2 certificate = TestCertificate();
        StartTlsServer server = new("ftp", certificate);
        AcceptingCheck check = new();

        int exitCode = await RunWithCheckAsync(server, check, ["-sS", "-k", "-m", "60", "--ssl-reqd", UrlOf("ftp"), "--next", "-sS", "-k", "-m", "60", "--ssl-reqd", "--test-check", UrlOf("ftp")]);

        Assert.AreEqual(0, exitCode, StandardErrorText + server.Failures);
        Assert.AreEqual("hellohello", Encoding.UTF8.GetString(standardOutput.ToArray()));
        CollectionAssert.AreEqual(new[] { 2 }, server.CountOverTls("RETR"));
        CollectionAssert.AreEqual(new[] { "localhost:18431 CN=starttls", "localhost:18431 CN=starttls" }, check.Checked, "the kept control connection, then the data connection");
    }

    [TestMethod]
    public async Task RunAsync_TwoUrlsUnderOneCheck_ChecksTheControlConnectionOnce()
    {
        using X509Certificate2 certificate = TestCertificate();
        StartTlsServer server = new("ftp", certificate);
        AcceptingCheck check = new();

        int exitCode = await RunWithCheckAsync(server, check, ["-sS", "-k", "-m", "60", "--ftp-ssl-control", "--test-check", UrlOf("ftp"), UrlOf("ftp")]);

        Assert.AreEqual(0, exitCode, StandardErrorText + server.Failures);
        CollectionAssert.AreEqual(new[] { 2 }, server.CountOverTls("RETR"));
        Assert.HasCount(1, check.Checked);
    }

    /// <summary>
    /// curl 8.24.0 opened a second control connection for each of these second groups, measured with
    /// <c>Record-CurlExchange.ps1 -Ftp</c> (BL-7098). The certificate is self-signed and the pin is wrong, so each ends
    /// on the handshake of its own connection.
    /// </summary>
    [TestMethod]
    [DataRow("--ssl-reqd", 60)]
    [DataRow("--ftp-ssl-control", 60)]
    [DataRow("--ssl", 60)]
    [DataRow("--ssl-reqd", 90, "-k", "--pinnedpubkey", "sha256//AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    public async Task RunAsync_SecondGroupVerifiesWhatTheInsecureFirstDidNot_OpensAConnectionItRefuses(string tlsOption, int expectedExitCode, params string[] secondGroupOptions)
    {
        using X509Certificate2 certificate = TestCertificate();
        StartTlsServer server = new("ftp", certificate);

        int exitCode = await RunAsync(server, ["-sS", "-k", "-m", "60", tlsOption, UrlOf("ftp"), "--next", "-sS", "-m", "60", tlsOption, .. secondGroupOptions, UrlOf("ftp")]);

        Assert.AreEqual(expectedExitCode, exitCode, StandardErrorText + server.Failures);
        CollectionAssert.AreEqual(new[] { 1, 0 }, server.CountOverTls("RETR"), "only the insecure group ran its transfer");
        Assert.IsEmpty(server.CommandsOverTls[1], "the unverified server was sent nothing");
    }

    [TestMethod]
    public async Task RunAsync_SecondGroupNamesAnotherCaFile_OpensItsOwnControlConnection()
    {
        using X509Certificate2 certificate = TestCertificate();
        StartTlsServer server = new("ftp", certificate);
        string caFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(caFile, certificate.ExportCertificatePem());

            int exitCode = await RunAsync(server, ["-sS", "-k", "-m", "60", "--ssl-reqd", UrlOf("ftp"), "--next", "-sS", "-k", "-m", "60", "--ssl-reqd", "--cacert", caFile, UrlOf("ftp")]);

            Assert.AreEqual(0, exitCode, StandardErrorText + server.Failures);
            CollectionAssert.AreEqual(new[] { 1, 1 }, server.CountOverTls("RETR"));
        }
        finally
        {
            File.Delete(caFile);
        }
    }

    private static string UrlOf(string scheme) => $"{scheme}://localhost:{ControlPort}/{(scheme == "ftp" ? "file.txt" : string.Empty)}";

    /// <summary>Runs curl over the production connectors, connection cache, TLS providers and checks, with only the TCP dial and the name lookup replaced.</summary>
    private Task<int> RunAsync(StartTlsServer server, string[] arguments) =>
        AfterServerFinishedAsync(server, CurlComposition.CreateRunner(
                standardOutput,
                standardError,
                new MemoryStream(),
                server,
                new LoopbackDnsResolver(),
                new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"))
            .RunAsync(arguments));

    /// <summary>Runs curl with <paramref name="check" /> behind <c>--test-check</c>, over the production connection cache and TLS providers.</summary>
    private Task<int> RunWithCheckAsync(StartTlsServer server, ICertificateCheckHook check, string[] arguments) =>
        AfterServerFinishedAsync(server, CurlComposition.CreateRunner(
                standardOutput,
                standardError,
                new MemoryStream(),
                new DialingConnector(server),
                new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"),
                runConnections: new ConnectionCache(TimeProvider.System),
                extensionOptions: [CheckOption],
                extensionCertificateCheckHookActivators: [values => values.IsGiven(CheckOption) ? check : null])
            .RunAsync(arguments));
    // Waiting for the server sides means what the server saw is complete before a test reads it.
    private static async Task<int> AfterServerFinishedAsync(StartTlsServer server, Task<int> run)
    {
        int exitCode = await run;
        await server.FinishedAsync();
        return exitCode;
    }

    private static X509Certificate2 TestCertificate()
    {
        using RSA key = RSA.Create(2048);
        CertificateRequest request = new("CN=starttls", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using X509Certificate2 created = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return TestServerCertificateKeys.Persist(created);
    }

    /// <summary>Lets every chain stand and records the server and the leaf each check was given.</summary>
    private sealed class AcceptingCheck : ICertificateCheckHook
    {
        public ExtensionOption Option => CheckOption;

        public List<string> Checked { get; } = [];

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken)
        {
            using X509Certificate2 leaf = X509CertificateLoader.LoadCertificate(peerCertificates[0].Span);
            Checked.Add($"{host}:{port} {leaf.Subject}");
            return ValueTask.FromResult<string?>(null);
        }
    }

    /// <summary>Connects to the server's loopback address, whatever the target's host.</summary>
    private sealed class DialingConnector(StartTlsServer server) : IConnector
    {
        public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            ConnectResult.Connected((await server.DialAsync(new IPEndPoint(IPAddress.Loopback, target.Port), cancellationToken)).Connection);
    }

    /// <summary>
    /// Dials an in-memory server of one protocol that upgrades each connection in place, and records the commands each
    /// connection carried over TLS. An FTP data connection sends <c>hello</c>, over TLS after <c>PROT P</c>.
    /// </summary>
    private sealed class StartTlsServer(string scheme, X509Certificate2 certificate) : ITcpDialer
    {
        private const int DataPort = 18432;

        private bool protectsData;

        public List<List<string>> CommandsOverTls { get; } = [];

        private readonly List<Task> serving = [];

        private readonly ConcurrentQueue<Exception> failures = new();

        /// <summary>What ended any server side early, for a failed assertion's message.</summary>
        public string Failures => string.Join(Environment.NewLine, failures);

        // The run is over, so every connection is closed and every server side ends: what it saw is then complete.
        public Task FinishedAsync() => Task.WhenAll(serving).WaitAsync(TimeSpan.FromSeconds(30));

        private async Task RecordingFailureAsync(Task side)
        {
            try
            {
                await side;
            }
            catch (Exception failure)
            {
                failures.Enqueue(failure);
            }
        }

        public int[] CountOverTls(string command) =>
            [.. CommandsOverTls.Select(commands => commands.Count(given => given.Split(' ').Contains(command)))];

        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
        {
            (InMemoryDuplexStream client, InMemoryDuplexStream server) = InMemoryDuplexStream.CreatePair();
            if (endPoint.Port == DataPort)
            {
                serving.Add(Task.Run(() => RecordingFailureAsync(ServeDataAsync(server)), CancellationToken.None));
            }
            else
            {
                List<string> commands = [];
                CommandsOverTls.Add(commands);
                serving.Add(Task.Run(() => RecordingFailureAsync(ServeControlAsync(server, commands)), CancellationToken.None));
            }

            IPEndPoint localEndPoint = new(IPAddress.Loopback, 50000 + CommandsOverTls.Count);
            return ValueTask.FromResult(new DialedTcpConnection(new StreamConnection(client, endPoint, localEndPoint), localEndPoint));
        }

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No Unix socket is dialled.");

        private async Task ServeDataAsync(InMemoryDuplexStream transport)
        {
            if (!protectsData)
            {
                await using (transport)
                {
                    await transport.WriteAsync("hello"u8.ToArray());
                }

                return;
            }

            await using SslStream tls = new(transport);
            await tls.AuthenticateAsServerAsync(certificate);
            await tls.WriteAsync("hello"u8.ToArray());
            await tls.ShutdownAsync();
        }

        private async Task ServeControlAsync(InMemoryDuplexStream transport, List<string> commands)
        {
            await SendAsync(transport, scheme switch { "imap" => "* OK ready", "pop3" => "+OK ready", _ => "220 ready" });
            bool isUpgrading = false;
            while (!isUpgrading && await ReadLineAsync(transport) is { } command)
            {
                isUpgrading = command.Contains("STARTTLS", StringComparison.Ordinal) || command == "STLS" || command.StartsWith("AUTH ", StringComparison.Ordinal);
                await SendAsync(transport, RepliesTo(command, offersUpgrade: true));
            }

            await using SslStream tls = new(transport);
            await tls.AuthenticateAsServerAsync(certificate);
            while (await ReadLineAsync(tls) is { } command)
            {
                commands.Add(command);
                protectsData |= command == "PROT P";
                await SendAsync(tls, RepliesTo(command, offersUpgrade: false));
            }
        }

        private string[] RepliesTo(string command, bool offersUpgrade) => scheme switch
        {
            "ftp" => FtpRepliesTo(command),
            "smtp" => SmtpRepliesTo(command, offersUpgrade),
            "imap" => ImapRepliesTo(command),
            _ => command switch { "CAPA" => ["+OK", "STLS", "."], "LIST" => ["+OK", "."], _ => ["+OK"] },
        };

        private static string[] FtpRepliesTo(string command) => command.Split(' ')[0] switch
        {
            "AUTH" => ["234 go on"],
            "USER" => ["331 password"],
            "PASS" => ["230 logged in"],
            "PBSZ" or "PROT" or "TYPE" => ["200 ok"],
            "PWD" => ["257 \"/\" is the directory"],
            "EPSV" => [$"229 Entering Extended Passive Mode (|||{DataPort}|)"],
            "SIZE" => ["213 5"],
            "RETR" => ["150 opening", "226 done"],
            _ => ["500 unknown"],
        };

        private static string[] SmtpRepliesTo(string command, bool offersUpgrade) => command.Split(' ')[0] switch
        {
            "EHLO" when offersUpgrade => ["250-ready", "250 STARTTLS"],
            "STARTTLS" => ["220 go on"],
            "HELP" => ["214 no help"],
            _ => ["250 ok"],
        };

        private static string[] ImapRepliesTo(string command)
        {
            string tag = command.Split(' ')[0];
            return command.EndsWith("CAPABILITY", StringComparison.Ordinal)
                ? ["* CAPABILITY IMAP4rev1 STARTTLS", $"{tag} OK done"]
                : [$"{tag} OK done"];
        }

        private static async Task SendAsync(Stream stream, params string[] replies)
        {
            await stream.WriteAsync(Encoding.ASCII.GetBytes(string.Concat(replies.Select(reply => reply + "\r\n"))));
            await stream.FlushAsync();
        }

        // One byte at a time, so nothing of the ClientHello after the upgrade command is read as a command.
        private static async Task<string?> ReadLineAsync(Stream stream)
        {
            StringBuilder line = new();
            byte[] one = new byte[1];
            while (await stream.ReadAsync(one) == 1)
            {
                if (one[0] == '\n')
                {
                    return line.ToString().TrimEnd('\r');
                }

                line.Append((char)one[0]);
            }

            return null;
        }
    }
}
