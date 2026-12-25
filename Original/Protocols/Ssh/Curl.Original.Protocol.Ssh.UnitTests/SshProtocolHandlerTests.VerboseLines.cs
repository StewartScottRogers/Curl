using System.Net;
using System.Security.Cryptography;
using System.Text;
using Curl.Original.Protocol.Ssh.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ssh;

/// <summary>
/// Pins the <c>-v</c> lines and received data <see cref="SshProtocolHandler" /> reports for
/// whole <c>sftp://</c> and <c>scp://</c> transfers against <see cref="InMemorySshServer" />,
/// in the order curl 8.21.0 wrote them against OpenSSH 10.2 on 2026-09-29 (BL-578,
/// ADR-0262). The connector's own <c>Trying</c> and <c>Established</c> lines are not the
/// handler's and do not appear.
/// </summary>
public sealed partial class SshProtocolHandlerTests
{
    private const string Start = "* SSH: private key file '' | * SSH: libssh2 cryptography backend: openssl compatible";

    private const string KeyedStart = "* SSH: private key file 'id_test' | * SSH: libssh2 cryptography backend: openssl compatible";

    // No key in HOME hands libssh2 the empty path, which OpenSSL's backend cannot open (BL-990).
    private const string NoKeyDenied =
        "* SSH: publickey authentication denied: Unable to extract public key from private key file: Unable to open private key file";

    private const string PasswordLogin =
        "* SSH: host offers authentication via: publickey,password | * SSH: trying private key file '' | "
        + NoKeyDenied + " | * SSH: initialized password authentication | "
        + "* SSH: authentication complete";

    [TestMethod]
    public async Task ExecuteAsync_SftpDownloadWithAPassword_ReportsCurlsLinesAndTheData()
    {
        InMemorySshServer server = ServerWithAFile();

        string lines = await RunRecordingLinesAsync(server, "sftp://files.example/f");

        AssertCheckedOutcomeDiagnostic();
        Assert.AreEqual(
            $"{Start} | * SSH: no knownhosts file configured | {PasswordLogin} | <= hello world | * Connection #0 to host files.example:22 left intact",
            lines);
    }

    [TestMethod]
    public async Task ExecuteAsync_ScpDownloadWithAKey_ReportsTheKeyAndTheConnectionEstablished()
    {
        byte[] publicKey = Convert.FromBase64String(TestUserKeys.RsaPublicKeyFile.Split(' ')[1]);
        InMemorySshServer server = new(User, Password) { AuthorizedPublicKey = publicKey };
        server.Files["/f"] = Hello;

        string lines = await RunRecordingLinesAsync(
            server,
            "scp://files.example:2222/f",
            new SshOptions { PrivateKeyPath = "id_test" },
            new Dictionary<string, string> { ["id_test"] = TestUserKeys.RsaPkcs1 },
            credentials: new NetworkCredential(User, string.Empty));

        AssertCheckedOutcomeDiagnostic();
        Assert.AreEqual(
            $"{KeyedStart} | * SSH: no knownhosts file configured | * SSH: host offers authentication via: publickey,password | "
            + "* SSH: trying private key file 'id_test' | * SSH: authenticated via publickey | * SSH: authentication complete | "
            + "* SSH: connection established | <= hello world | * Connection #0 to host files.example:2222 left intact",
            lines);
    }

    [TestMethod]
    public async Task ExecuteAsync_KnownHostsHasAnotherKey_ReportsTheCheckAndClosesTheConnectionAsMeasured()
    {
        InMemorySshServer server = ServerWithAFile();
        string otherKey = TestUserKeys.RsaPublicKeyFile.Split(' ')[1];

        string lines = await RunRecordingLinesAsync(
            server,
            "sftp://files.example/f",
            new SshOptions { KnownHostsPath = "known_hosts" },
            new Dictionary<string, string> { ["known_hosts"] = $"{Host} ssh-rsa {otherKey}\n" });

        AssertCheckedOutcomeDiagnostic();
        Assert.AreEqual(
            $"{Start} | * SSH: found host 'files.example' in 'known_hosts' | * SSH: set 'rsa-sha2-256,rsa-sha2-512,ssh-rsa' as hostkey type | "
            + $"* SSH: host check 1, key: {otherKey} | * SSH: knownhost check failed | * closing connection #0",
            lines);
    }

    [TestMethod]
    public async Task ExecuteAsync_KnownHostsNamesTheKey_ReportsTheMatch()
    {
        InMemorySshServer server = ServerWithAFile();

        string lines = await RunRecordingLinesAsync(
            server,
            "sftp://files.example/f",
            new SshOptions { KnownHostsPath = "known_hosts" },
            new Dictionary<string, string> { ["known_hosts"] = server.KnownHostsLine(Host) });

        AssertCheckedOutcomeDiagnostic();
        StringAssert.Contains(
            lines,
            $"* SSH: host check 0, key: {Convert.ToBase64String(server.HostKeyBlob)} | * SSH: knownhost entry matches host key | * SSH: host offers");
    }

    [TestMethod]
    public async Task ExecuteAsync_KnownHostsFileMissing_ReportsItUnreadAndTheHostNotFound()
    {
        string lines = await RunRecordingLinesAsync(ServerWithAFile(), "sftp://files.example/f", new SshOptions { KnownHostsPath = "known_hosts" });

        AssertCheckedOutcomeDiagnostic();
        Assert.AreEqual(
            $"{Start} | * SSH: failed to read known hosts from known_hosts | * SSH: did not find host 'files.example' in 'known_hosts' | "
            + "* SSH: host check 2, key: <none> | * SSH: knownhost check failed | * closing connection #0",
            lines);
    }

    [TestMethod]
    public async Task ExecuteAsync_FingerprintsGiven_ReportsBothComparisons()
    {
        InMemorySshServer server = ServerWithAFile();
        string sha256 = Convert.ToBase64String(SHA256.HashData(server.HostKeyBlob));
        string md5 = Convert.ToHexStringLower(MD5.HashData(server.HostKeyBlob));

        string lines = await RunRecordingLinesAsync(server, "sftp://files.example/f", new SshOptions { HostPublicKeySha256 = server.HostKeySha256, HostPublicKeyMd5 = md5 });

        AssertCheckedOutcomeDiagnostic();
        StringAssert.StartsWith(
            lines,
            $"{Start} | * SSH: SHA256 public key '{server.HostKeySha256}' | * SSH: SHA256 fingerprint '{sha256}' | * SSH: SHA256 checksum match | "
            + $"* SSH: MD5 public key '{md5}' | * SSH: MD5 fingerprint '{md5}' | * SSH: MD5 checksum match | * SSH: host offers");
    }

    [TestMethod]
    public async Task ExecuteAsync_Md5FingerprintDiffers_WritesTheDenialAsALineAndClosesTheConnection()
    {
        InMemorySshServer server = ServerWithAFile();
        string md5 = Convert.ToHexStringLower(MD5.HashData(server.HostKeyBlob));

        string lines = await RunRecordingLinesAsync(server, "sftp://files.example/f", new SshOptions { HostPublicKeyMd5 = "00" });

        AssertCheckedOutcomeDiagnostic();
        Assert.AreEqual(
            $"{Start} | * SSH: MD5 public key '00' | * SSH: MD5 fingerprint '{md5}' | "
            + $"* Denied establishing ssh session: mismatch MD5 fingerprint. Remote {md5} is not equal to 00 | * closing connection #0",
            lines);
    }

    [TestMethod]
    public async Task ExecuteAsync_WrongPassword_ReportsTheAgentThenTheAuthenticationFailureAsMeasured()
    {
        string lines = await RunRecordingLinesAsync(ServerWithAFile(), "sftp://files.example/f", credentials: new NetworkCredential(User, "wrong"));

        AssertCheckedOutcomeDiagnostic();
        StringAssert.EndsWith(
            lines,
            NoKeyDenied + " | * SSH: trying publickey authentication via agent | "
            + "* SSH: failure connecting to agent | * Authentication failure | * closing connection #0");
    }

    [TestMethod]
    public async Task ExecuteAsync_WrongPasswordAndTheKeyInTheAgent_AuthenticatesThroughTheAgentAsMeasured()
    {
        byte[] publicKey = Convert.FromBase64String(TestUserKeys.RsaPublicKeyFile.Split(' ')[1]);
        InMemorySshServer server = new(User, Password) { AuthorizedPublicKey = publicKey };
        server.Files["/f"] = Hello;
        InMemorySshAgent agent = new InMemorySshAgent().Add(TestUserKeys.RsaPkcs1, "k1-comment");

        string lines = await RunRecordingLinesAsync(server, "sftp://files.example/f", credentials: new NetworkCredential(User, "wrong"), agent: agent);

        AssertCheckedOutcomeDiagnostic();
        StringAssert.EndsWith(
            lines,
            NoKeyDenied + " | * SSH: trying publickey authentication via agent | "
            + "* SSH: agent authenticated user 'tester' with key 'k1-comment' | * SSH: authentication complete | <= hello world | "
            + "* Connection #0 to host files.example:22 left intact");
        CollectionAssert.Contains(server.Events.ToList(), "auth publickey tester ok", "the server verified the agent's signature");
    }

    [TestMethod]
    public async Task ExecuteAsync_SftpFileMissing_WritesTheFailureAndLeavesTheConnectionIntactAsMeasured()
    {
        string lines = await RunRecordingLinesAsync(ServerWithAFile(), "sftp://files.example/missing.txt");

        AssertCheckedOutcomeDiagnostic();
        StringAssert.EndsWith(
            lines,
            "* SSH: authentication complete | * Could not open remote file for reading: No such file or directory | "
            + "* Connection #0 to host files.example:22 left intact");
    }

    [TestMethod]
    public async Task ExecuteAsync_SftpSubsystemFails_WritesTheFailureAndClosesTheConnection()
    {
        string lines = await RunRecordingLinesAsync(new InMemorySshServer(User, Password) { RefusesSessionChannels = true }, "sftp://files.example/f");

        AssertCheckedOutcomeDiagnostic();
        StringAssert.EndsWith(lines, "* SSH: authentication complete | * Failure initializing sftp session: Unable to startup channel | * closing connection #0");
    }

    [TestMethod]
    public async Task ExecuteAsync_ScpChannelRefused_WritesTheFailureAndLeavesTheConnectionIntact()
    {
        string lines = await RunRecordingLinesAsync(new InMemorySshServer(User, Password) { RefusesSessionChannels = true }, "scp://files.example/f");

        AssertCheckedOutcomeDiagnostic();
        StringAssert.EndsWith(lines, "* SSH: connection established | * Channel open failure (connect failed) | * Connection #0 to host files.example:22 left intact");
    }

    [TestMethod]
    public async Task ExecuteAsync_ScpServerHangsUpOnTheChannelOpen_WritesLibssh2sUnexpectedError()
    {
        string lines = await RunRecordingLinesAsync(new InMemorySshServer(User, Password) { HangsUpOnChannelOpen = true }, "scp://files.example/f");

        AssertCheckedOutcomeDiagnostic();
        StringAssert.EndsWith(lines, "* SSH: connection established | * Unexpected error | * Connection #0 to host files.example:22 left intact");
    }

    [TestMethod]
    public async Task ExecuteAsync_PresetWithoutABackend_ReportsNoBackendLine()
    {
        InMemorySshServer server = ServerWithAFile();
        TranscriptTransferEvents events = new();
        TransferContext context = new() { Url = CurlUrl.Parse("sftp://files.example/f"), Output = new MemoryStream(), Events = events };
        ArrangeTransfer(context);

        TransferResult result = await Handler(server, preferences: SshAlgorithmPreferences.Full).ExecuteAsync(context);
        await server.WhenSessionsEndAsync();

        ActTransfer(result, context, server);
        AssertTextDiagnostic("second transcript line", "* SSH: no knownhosts file configured", events.Transcript[1]);
        Assert.AreEqual("* SSH: private key file ''", events.Transcript[0]);
        Assert.AreEqual("* SSH: no knownhosts file configured", events.Transcript[1]);
    }

    [TestMethod]
    [DataRow(CurlExitCode.PartialFile, "end of response with 5 bytes missing", "* end of response with 5 bytes missing", DisplayName = "curl's failf writes a short file's message")]
    [DataRow(CurlExitCode.Ssh, "Error in the SSH layer", "", DisplayName = "the SSH layer's error has no message of its own")]
    public void ReportReturnedFailure_WritesTheMessagesCurlsFailfWrites(CurlExitCode exitCode, string message, string expected)
    {
        TranscriptTransferEvents events = new();
        Diagnostics.Arrange("failure", $"{exitCode}: {message}");

        SshProtocolHandler.ReportReturnedFailure(events, TransferResult.Failure(exitCode, message, 5));
        SshProtocolHandler.ReportReturnedFailure(events, TransferResult.Success(5));

        Diagnostics.Act("transcript", string.Join(" | ", events.Transcript));
        AssertTextDiagnostic("transcript", expected, string.Join(" | ", events.Transcript));
        Assert.AreEqual(expected, string.Join(" | ", events.Transcript));
    }

    [TestMethod]
    public async Task ExecuteAsync_SftpUpload_ReportsTheSentDataAndTheUploadSentOffAsMeasured()
    {
        string lines = await RunRecordingLinesAsync(new InMemorySshServer(User, Password), "sftp://files.example/up.txt", upload: Hello);

        AssertCheckedOutcomeDiagnostic();
        Assert.AreEqual(
            $"{Start} | * SSH: no knownhosts file configured | {PasswordLogin} | => hello world | * upload completely sent off: 11 bytes | "
            + "* Connection #0 to host files.example:22 left intact",
            lines);
    }

    [TestMethod]
    public async Task ExecuteAsync_ScpUpload_ReportsTheSentDataAfterTheConnectionEstablishedAsMeasured()
    {
        string lines = await RunRecordingLinesAsync(new InMemorySshServer(User, Password), "scp://files.example/up.txt", upload: Hello);

        AssertCheckedOutcomeDiagnostic();
        Assert.AreEqual(
            $"{Start} | * SSH: no knownhosts file configured | {PasswordLogin} | * SSH: connection established | => hello world | "
            + "* upload completely sent off: 11 bytes | * Connection #0 to host files.example:22 left intact",
            lines);
    }

    [TestMethod]
    [DataRow("sftp", "* SSH: authentication complete", DisplayName = "sftp")]
    [DataRow("scp", "* SSH: connection established", DisplayName = "scp")]
    public async Task ExecuteAsync_EmptyUpload_ReportsTheRequestSentOffAsMeasured(string scheme, string lastSessionLine)
    {
        string lines = await RunRecordingLinesAsync(new InMemorySshServer(User, Password), $"{scheme}://files.example/up.txt", upload: []);

        AssertCheckedOutcomeDiagnostic();
        StringAssert.EndsWith(lines, $"{lastSessionLine} | * Request completely sent off | * Connection #0 to host files.example:22 left intact");
    }

    [TestMethod]
    [DataRow("sftp", "30000 30000 5536 4464", DisplayName = "sftp: WRITEs of at most 30000 bytes")]
    [DataRow("scp", "32700 32700 136 4464", DisplayName = "scp: channel writes of at most 32700 bytes")]
    public async Task ExecuteAsync_LargeUpload_ReportsEachBlockLibssh2SendsAsMeasured(string scheme, string expectedSizes)
    {
        TranscriptTransferEvents events = new();
        InMemorySshServer server = new(User, Password);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse($"{scheme}://files.example/up.bin"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential(User, Password),
            Upload = new MemoryStream(new byte[70000]),
            Events = events,
        };
        ArrangeTransfer(context);

        TransferResult result = await Handler(server).ExecuteAsync(context);
        await server.WhenSessionsEndAsync();

        ActTransfer(result, context, server);
        Diagnostics.Assert("block sizes", expectedSizes, string.Join(' ', events.Transcript.Where(line => line.StartsWith("=> ", StringComparison.Ordinal)).Select(line => line.Length - 3)));
        Assert.AreEqual(expectedSizes, string.Join(' ', events.Transcript.Where(line => line.StartsWith("=> ", StringComparison.Ordinal)).Select(line => line.Length - 3)));
        Assert.AreEqual(70000, server.Files["/up.bin"].Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_KeyboardInteractiveSucceeds_ReportsTheAgentThenTheMethodAsMeasured()
    {
        InMemorySshServer server = new(User, Password) { OffersKeyboardInteractive = true };
        server.Files["/f"] = Hello;

        string lines = await RunRecordingLinesAsync(server, "scp://files.example/f");

        AssertCheckedOutcomeDiagnostic();
        Assert.AreEqual(
            $"{Start} | * SSH: no knownhosts file configured | * SSH: host offers authentication via: publickey,keyboard-interactive | "
            + $"* SSH: trying private key file '' | {NoKeyDenied} | * SSH: trying publickey authentication via agent | "
            + "* SSH: failure connecting to agent | * SSH: initialized keyboard interactive authentication | * SSH: authentication complete | "
            + "* SSH: connection established | <= hello world | * Connection #0 to host files.example:22 left intact",
            lines);
    }

    [TestMethod]
    public async Task ExecuteAsync_ScpFileShort_ReportsTheEndAsEmptyDataAndClosesTheConnectionAsMeasured()
    {
        InMemorySshServer server = new(User, Password) { ScpFileShortBy = 5 };
        server.Files["/f"] = Hello;

        string lines = await RunRecordingLinesAsync(server, "scp://files.example/f");

        AssertCheckedOutcomeDiagnostic();
        StringAssert.EndsWith(lines, "* SSH: connection established | <= hello world | <=  | * end of response with 5 bytes missing | * closing connection #0");
    }

    [TestMethod]
    public async Task ExecuteAsync_ScpConnectionResetDuringTheBytes_ClosesTheConnectionWithoutALineAsMeasured()
    {
        InMemorySshServer server = new(User, Password) { ResetsAt = "scp data" };
        server.Files["/f"] = Encoding.ASCII.GetBytes(new string('a', 20000));

        string lines = await RunRecordingLinesAsync(server, "scp://files.example/f");

        AssertCheckedOutcomeDiagnostic();
        StringAssert.EndsWith(lines, "a | * closing connection #0");
        Assert.DoesNotContain("Error in the SSH layer", lines);
    }

    [TestMethod]
    [DataRow(CurlExitCode.PartialFile, "end of response with 5 bytes missing", false, true, DisplayName = "a short file")]
    [DataRow(CurlExitCode.Ssh, "Error in the SSH layer", false, true, DisplayName = "the connection lost during a file's bytes")]
    [DataRow(CurlExitCode.Ssh, "Error in the SSH layer", true, false, DisplayName = "the connection lost during a directory listing")]
    [DataRow(CurlExitCode.RemoteFileNotFound, "Could not open remote file for reading: No such file or directory", false, false, DisplayName = "another failure")]
    public void FailedWhileTransferring_TellsTheFailuresAfterWhichCurlClosesTheConnection(CurlExitCode exitCode, string message, bool listsDirectory, bool expected)
    {
        Diagnostics.Arrange("failure", $"{exitCode}: {message}");
        Diagnostics.Arrange("lists directory", listsDirectory);

        bool closes = SshProtocolHandler.FailedWhileTransferring(TransferResult.Failure(exitCode, message, 0), listsDirectory);

        Diagnostics.Act("closes", closes);
        Diagnostics.Assert("closes", expected, closes);
        Assert.AreEqual(expected, closes);
    }

    [TestMethod]
    public void FailedWhileTransferring_Success_LeavesTheConnection()
    {
        Diagnostics.Arrange("result", TransferResult.Success(5));
        Diagnostics.Act("closes", SshProtocolHandler.FailedWhileTransferring(TransferResult.Success(5), listsDirectory: false));
        Diagnostics.Assert("closes", false, SshProtocolHandler.FailedWhileTransferring(TransferResult.Success(5), listsDirectory: false));
        Assert.IsFalse(SshProtocolHandler.FailedWhileTransferring(TransferResult.Success(5), listsDirectory: false));
    }

    private static InMemorySshServer ServerWithAFile()
    {
        InMemorySshServer server = new(User, Password);
        server.Files["/f"] = Hello;
        return server;
    }

    private async Task<string> RunRecordingLinesAsync(
        InMemorySshServer server,
        string url,
        SshOptions? options = null,
        Dictionary<string, string>? files = null,
        NetworkCredential? credentials = null,
        ISshAgentConnector? agent = null,
        byte[]? upload = null)
    {
        TranscriptTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Upload = upload is null ? null : new MemoryStream(upload),
            Credentials = credentials ?? new NetworkCredential(User, Password),
            Ssh = options,
            Events = events,
        };
        ArrangeTransfer(context);

        TransferResult result = await Handler(server, files, agent: agent).ExecuteAsync(context);
        await server.WhenSessionsEndAsync();

        ActTransfer(result, context, server);
        return string.Join(" | ", events.Transcript);
    }
}
