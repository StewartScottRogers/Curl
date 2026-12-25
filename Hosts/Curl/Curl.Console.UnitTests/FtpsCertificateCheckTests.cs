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
/// Pins that both of an FTPS transfer's connections are put to an extension's certificate check (BL-7069, BL-7062,
/// ADR-1690): a refused control connection exits 60 before any data connection is opened, and a refused data
/// connection exits 60 with none of the file written. The data connection is checked with the control connection's port.
/// </summary>
[TestClass]
public sealed class FtpsCertificateCheckTests
{
    private const int ControlPort = 18421;

    private const string Refusal = "the chain is not the expected one";

    private static readonly ExtensionOption CheckOption = new("test-check", ExtensionOptionArgument.None, "Test check");

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();

    private string StandardErrorText => Encoding.UTF8.GetString(standardError.ToArray());

    [TestMethod]
    public async Task RunAsync_CheckLetsBothChainsStand_DownloadsTheFile()
    {
        using X509Certificate2 control = TestCertificate("control");
        using X509Certificate2 data = TestCertificate("data");
        FtpsServer server = new(control, data);
        ChainRefusingCheck check = new(refusedLeaf: null);

        int exitCode = await RunAsync(server, check);

        Assert.AreEqual(0, exitCode, StandardErrorText);
        Assert.AreEqual("hello", Encoding.UTF8.GetString(standardOutput.ToArray()));
        CollectionAssert.AreEqual(new int?[] { ControlPort, ControlPort }, check.GivenPorts);
    }

    [TestMethod]
    public async Task RunAsync_CheckRefusesTheDataConnectionsChain_ExitsSixtyAndWritesNothing()
    {
        using X509Certificate2 control = TestCertificate("control");
        using X509Certificate2 data = TestCertificate("data");
        FtpsServer server = new(control, data);

        int exitCode = await RunAsync(server, new ChainRefusingCheck(data.RawData));

        Assert.AreEqual(60, exitCode, StandardErrorText);
        StringAssert.Contains(StandardErrorText, $"curl: (60) {Refusal}");
        Assert.AreEqual(0, standardOutput.Length);
        Assert.AreEqual(1, server.DataConnections);
    }

    [TestMethod]
    public async Task RunAsync_CheckRefusesTheControlConnectionsChain_ExitsSixtyWithoutADataConnection()
    {
        using X509Certificate2 control = TestCertificate("control");
        using X509Certificate2 data = TestCertificate("data");
        FtpsServer server = new(control, data);

        int exitCode = await RunAsync(server, new ChainRefusingCheck(control.RawData));

        Assert.AreEqual(60, exitCode, StandardErrorText);
        StringAssert.Contains(StandardErrorText, $"curl: (60) {Refusal}");
        Assert.AreEqual(0, server.DataConnections);
        Assert.IsEmpty(server.CommandsOverTls);
    }

    private Task<int> RunAsync(FtpsServer server, ChainRefusingCheck check) =>
        CurlComposition.CreateRunner(
                standardOutput,
                standardError,
                new MemoryStream(),
                server,
                new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"),
                extensionOptions: [CheckOption],
                extensionCertificateCheckHookActivators: [values => values.IsGiven(CheckOption) ? check : null])
            .RunAsync(["-sS", "-k", "-m", "60", "--ssl-reqd", "--test-check", $"ftp://localhost:{ControlPort}/file.txt"]);

    private static X509Certificate2 TestCertificate(string name)
    {
        using RSA key = RSA.Create(2048);
        CertificateRequest request = new($"CN={name}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using X509Certificate2 created = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return TestServerCertificateKeys.Persist(created);
    }

    /// <summary>Refuses a chain whose leaf is the given one, and records the port each check was given.</summary>
    private sealed class ChainRefusingCheck(byte[]? refusedLeaf) : ICertificateCheckHook
    {
        public ExtensionOption Option => CheckOption;

        public List<int?> GivenPorts { get; } = [];

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken)
        {
            GivenPorts.Add(port);
            return ValueTask.FromResult(refusedLeaf is not null && peerCertificates[0].Span.SequenceEqual(refusedLeaf) ? Refusal : null);
        }
    }

    /// <summary>An in-memory FTP server with <c>AUTH TLS</c> and one passive data connection, each connection with its own certificate.</summary>
    private sealed class FtpsServer(X509Certificate2 controlCertificate, X509Certificate2 dataCertificate) : IConnector
    {
        private const int DataPort = 18422;

        public int DataConnections { get; private set; }

        public List<string> CommandsOverTls { get; } = [];

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            (InMemoryDuplexStream client, InMemoryDuplexStream server) = InMemoryDuplexStream.CreatePair();
            if (target.Port == ControlPort)
            {
                _ = Task.Run(() => ServeControlAsync(server), CancellationToken.None);
            }
            else
            {
                DataConnections++;
                _ = Task.Run(() => ServeDataAsync(server), CancellationToken.None);
            }

            return ValueTask.FromResult(ConnectResult.Connected(new StreamConnection(client, new IPEndPoint(IPAddress.Loopback, target.Port), new IPEndPoint(IPAddress.Loopback, 50000 + target.Port % 100))));
        }

        private async Task ServeDataAsync(InMemoryDuplexStream transport)
        {
            await using SslStream tls = new(transport);
            await tls.AuthenticateAsServerAsync(dataCertificate);
            await tls.WriteAsync("hello"u8.ToArray());
            await tls.ShutdownAsync();
        }

        private async Task ServeControlAsync(InMemoryDuplexStream transport)
        {
            await SendAsync(transport, "220 ready");
            while (await ReadLineAsync(transport) is { } command)
            {
                bool isAuth = command.StartsWith("AUTH ", StringComparison.Ordinal);
                await SendAsync(transport, isAuth ? "234 go on" : "500 not without TLS");
                if (isAuth)
                {
                    break;
                }
            }

            await using SslStream tls = new(transport);
            await tls.AuthenticateAsServerAsync(controlCertificate);
            while (await ReadLineAsync(tls) is { } command)
            {
                CommandsOverTls.Add(command);
                foreach (string reply in RepliesTo(command))
                {
                    await SendAsync(tls, reply);
                }
            }
        }

        private static string[] RepliesTo(string command) => command.Split(' ')[0] switch
        {
            "USER" => ["331 password"],
            "PASS" => ["230 logged in"],
            "PBSZ" or "PROT" or "TYPE" => ["200 ok"],
            "PWD" => ["257 \"/\" is the directory"],
            "EPSV" => [$"229 Entering Extended Passive Mode (|||{DataPort}|)"],
            "SIZE" => ["213 5"],
            "RETR" => ["150 opening", "226 done"],
            "QUIT" => ["221 bye"],
            _ => ["500 unknown"],
        };

        private static async Task SendAsync(Stream stream, string reply)
        {
            await stream.WriteAsync(Encoding.ASCII.GetBytes(reply + "\r\n"));
            await stream.FlushAsync();
        }

        // One byte at a time, so nothing of the ClientHello after AUTH is read as a command.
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
