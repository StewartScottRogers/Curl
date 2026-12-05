using System.Text;
using Curl.Cli;
using Curl.Engine;
using Curl.Original.Protocol.Ssh.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins <c>sftp://</c> and <c>scp://</c> end to end through the production composition: the
/// <see cref="Curl.Original.Protocol.Ssh.SshProtocolHandler" /> <see cref="EngineComposition.CreateProtocolHandlers" />
/// registers, connected to the <see cref="InMemorySshServer" /> of <c>Curl.Original.Protocol.Ssh.UnitTests</c>
/// in place of the network. The outcomes are those BL-569 and BL-574 measured from curl 8.21.0: the
/// file's bytes on standard output, nothing on standard error and exit 0, or exit 78 with curl's
/// line for a missing file.
/// </summary>
[TestClass]
public sealed class CurlCompositionSshTests
{
    private const string User = "tester";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private const string Password = "secret";

    private static readonly byte[] Hello = "hello world"u8.ToArray();

    [TestMethod]
    [DataRow("sftp", "subsystem sftp")]
    [DataRow("scp", "exec scp -pf '/data/hello.txt'")]
    public async Task CreateRunner_SshDownload_WritesTheFileAndExitsZero(string scheme, string channelRequest)
    {
        InMemorySshServer server = new(User, Password);
        server.Files["/data/hello.txt"] = Hello;

        Diagnostics.Arrange("scheme", scheme);
        Diagnostics.Arrange("expected channel request", channelRequest);

        (int exitCode, string standardOutput, string standardError) = await RunAsync(
            server, ["-k", "-u", $"{User}:{Password}", $"{scheme}://127.0.0.1:2222/data/hello.txt"]);

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Act("standard output", standardOutput);
        Diagnostics.Act("standard error", standardError);
        Diagnostics.Assert("standard output", "hello world", standardOutput);
        Assert.AreEqual("hello world", standardOutput);
        Assert.AreEqual(string.Empty, standardError);
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(("127.0.0.1", 2222, false), (server.Targets.Single().Host, server.Targets.Single().Port, server.Targets.Single().UseTls));
        await server.WhenSessionsEndAsync();
        CollectionAssert.Contains(server.Events.ToArray(), channelRequest);
        CollectionAssert.Contains(server.Events.ToArray(), "disconnect 11 Shutdown");
    }

    [TestMethod]
    public async Task CreateRunner_SftpWithoutAPort_ConnectsToPort22()
    {
        InMemorySshServer server = new(User, Password);
        server.Files["/f"] = Hello;

        Diagnostics.Arrange("url", "sftp://127.0.0.1/f");

        (int exitCode, _, _) = await RunAsync(server, ["-k", "-u", $"{User}:{Password}", "sftp://127.0.0.1/f"]);

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Act("connected port", server.Targets.Single().Port);
        Diagnostics.Assert("connected port", 22, server.Targets.Single().Port);
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(22, server.Targets.Single().Port);
    }

    [TestMethod]
    [DataRow("sftp", "curl: (78) Could not open remote file for reading: No such file or directory")]
    [DataRow("scp", "curl: (78) Failed to recv file")]
    public async Task CreateRunner_SshMissingFile_PrintsCurlsLineAndExits78(string scheme, string line)
    {
        InMemorySshServer server = new(User, Password);

        Diagnostics.Arrange("scheme", scheme);
        Diagnostics.Arrange("expected line", line);

        (int exitCode, string standardOutput, string standardError) = await RunAsync(
            server, ["-k", "-u", $"{User}:{Password}", $"{scheme}://127.0.0.1:2222/missing.txt"]);

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Act("standard output", standardOutput);
        Diagnostics.Act("standard error", standardError);
        Diagnostics.Assert("exit code", 78, exitCode);
        Assert.AreEqual(string.Empty, standardOutput);
        Assert.AreEqual(line + Environment.NewLine, standardError);
        Assert.AreEqual(78, exitCode);
    }

    [TestMethod]
    public async Task CreateRunner_KnownHostsFileListingTheServer_ChecksTheHostKeyAndDownloads()
    {
        InMemorySshServer server = new(User, Password);
        server.Files["/f"] = Hello;
        string knownHosts = Path.Combine(Path.GetTempPath(), $"curl-bl576-{Guid.NewGuid():N}");
        await File.WriteAllTextAsync(knownHosts, server.KnownHostsLine("[127.0.0.1]:2222"));
        Diagnostics.Arrange("url", "sftp://127.0.0.1:2222/f");
        Diagnostics.Arrange("known hosts line", server.KnownHostsLine("[127.0.0.1]:2222"));
        try
        {
            (int exitCode, string standardOutput, string standardError) = await RunAsync(
                server, ["--knownhosts", knownHosts, "-u", $"{User}:{Password}", "sftp://127.0.0.1:2222/f"]);

            Diagnostics.Act("exit code", exitCode);
            Diagnostics.Act("standard output", standardOutput);
            Diagnostics.Act("standard error", standardError);
            Diagnostics.Assert("exit code", 0, exitCode);
            Assert.AreEqual("hello world", standardOutput);
            Assert.AreEqual(string.Empty, standardError);
            Assert.AreEqual(0, exitCode);
        }
        finally
        {
            File.Delete(knownHosts);
        }
    }

    [TestMethod]
    public async Task CreateRunner_NoKnownHostsFileButTheHostKeyFingerprint_DownloadsWithoutAWarning()
    {
        InMemorySshServer server = new(User, Password);
        server.Files["/f"] = Hello;

        Diagnostics.Arrange("host key sha256", server.HostKeySha256);
        Diagnostics.Arrange("url", "scp://127.0.0.1:2222/f");

        (int exitCode, string standardOutput, string standardError) = await RunAsync(
            server, ["--hostpubsha256", server.HostKeySha256, "-u", $"{User}:{Password}", "scp://127.0.0.1:2222/f"], silent: false);

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Act("standard output", standardOutput);
        Diagnostics.Act("standard error", standardError);
        Diagnostics.Assert("exit code", 0, exitCode);
        Assert.AreEqual("hello world", standardOutput);
        Assert.AreEqual(string.Empty, standardError);
        Assert.AreEqual(0, exitCode);
    }

    [TestMethod]
    public async Task CreateRunner_NoKnownHostsFile_ConnectsThenRefusesTheHostKeyWithExit60()
    {
        InMemorySshServer server = new(User, Password);

        Diagnostics.Arrange("url", "sftp://127.0.0.1:2222/f");

        (int exitCode, string standardOutput, string standardError) = await RunAsync(server, ["sftp://127.0.0.1:2222/f"]);

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Act("standard error", standardError);
        Diagnostics.Act("connection targets", server.Targets.Count);
        Diagnostics.Assert("exit code", 60, exitCode);
        Assert.AreEqual(string.Empty, standardOutput);
        Assert.StartsWith("curl: (60) SSL peer certificate or SSH remote key was not OK", standardError);
        Assert.AreEqual(60, exitCode);
        Assert.HasCount(1, server.Targets, "curl 8.23.0 connects before it looks for the known_hosts file");
    }

    [TestMethod]
    [DataRow("scp")]
    [DataRow("sftp")]
    public async Task CreateRunner_ConnectionRefusedWithNoKnownHostsFile_Exits7NotFailedInit(string scheme)
    {
        Diagnostics.Arrange("url", scheme + "://127.0.0.1:1/");

        (int exitCode, string standardOutput, string standardError) = await RunAsync(new RefusingConnector(), [scheme + "://127.0.0.1:1/"]);

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Act("standard error", standardError);
        Diagnostics.Assert("exit code", 7, exitCode);
        Assert.AreEqual(string.Empty, standardOutput);
        Assert.StartsWith("curl: (7) ", standardError);
        Assert.AreEqual(7, exitCode);
    }

    [TestMethod]
    public async Task CreateRunner_Version_ListsScpAndSftp()
    {
        Diagnostics.Arrange("arguments", "-V");

        (int exitCode, string standardOutput, _) = await RunAsync(new InMemorySshServer(User, Password), ["-V"]);

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Act("standard output", standardOutput);
        Diagnostics.Assert("exit code", 0, exitCode);
        StringAssert.Contains(standardOutput, CurlVersionText.Lines(OperatingSystem.IsWindows(), OperatingSystem.IsMacOS())[2]);
        StringAssert.Contains(standardOutput, " rtsp scp sftp ");
        Assert.AreEqual(0, exitCode);
    }

    private static async Task<(int ExitCode, string StandardOutput, string StandardError)> RunAsync(
        IConnector server, string[] arguments, bool silent = true)
    {
        using MemoryStream standardOutput = new();
        using MemoryStream standardError = new();
        using MemoryStream standardInput = new();

        int exitCode = await CurlComposition
            .CreateRunner(standardOutput, standardError, standardInput, server, new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"))
            .RunAsync(silent ? ["-sS", .. arguments] : arguments);

        return (exitCode, Encoding.Latin1.GetString(standardOutput.ToArray()), Encoding.UTF8.GetString(standardError.ToArray()));
    }

    private sealed class RefusingConnector : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            ValueTask.FromResult(ConnectResult.Failed(CurlExitCode.CouldntConnect, "Could not connect to server"));
    }
}
