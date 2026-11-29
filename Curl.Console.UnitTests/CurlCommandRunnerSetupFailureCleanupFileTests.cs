using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins which of the <c>-c</c> jar, the <c>--hsts</c> file and the <c>--alt-svc</c> file a transfer that
/// fails before it is performed writes, as measured on 2026-11-28 with curl 8.21.0 (mingw, Schannel),
/// each file holding an entry before the run (BL-6109, STD-236).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerSetupFailureCleanupFileTests
{
    private const string Url = "http://127.0.0.1:1/a";

    private static readonly string[] CleanupFileOptions = ["-s", "-c", "jar.txt", "--hsts", "hs.txt", "--alt-svc", "as.txt"];

    private readonly InMemoryFileSystem fileSystem = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestInitialize]
    public void AddFiles()
    {
        fileSystem.ExistingContent["jar.txt"] = Encoding.Latin1.GetBytes("127.0.0.1\tFALSE\t/\tFALSE\t0\tkeep\tme\n");
        fileSystem.ExistingContent["up.txt"] = Encoding.Latin1.GetBytes("up");
        fileSystem.UnreadablePaths.Add("nofile.txt");
        fileSystem.UnwritablePaths.Add("nodir/x");
    }

    [TestMethod]
    [DataRow(new[] { "-F", "f=@nofile.txt", Url }, 26, DisplayName = "-F missing file")]
    [DataRow(new[] { "-Z", "-F", "f=@nofile.txt", Url }, 26, DisplayName = "-Z -F missing file")]
    [DataRow(new[] { "-D", "nodir/x", Url }, 23, DisplayName = "-D file that cannot be opened")]
    [DataRow(new[] { "-g", "http://[bad/" }, 3, DisplayName = "URL curl cannot parse")]
    public async Task RunAsync_FailureBeforeLibcurlIsSetUp_WritesNoCleanupFile(string[] arguments, int expectedExitCode)
    {
        int exitCode = await RunAsync(arguments);

        Diagnostics.Assert("exit code", expectedExitCode, exitCode);
        Diagnostics.Assert("files written", string.Empty, WrittenCleanupFiles());
        Assert.AreEqual(expectedExitCode, exitCode);
        Assert.AreEqual(string.Empty, WrittenCleanupFiles());
    }

    [TestMethod]
    [DataRow(new[] { "-T", "nofile.txt", Url }, 26, DisplayName = "-T missing file")]
    [DataRow(new[] { "-Z", "-T", "nofile.txt", Url }, 26, DisplayName = "-Z -T missing file")]
    [DataRow(new[] { "-Z", "-T", "up.txt", Url, "-T", "nofile.txt", Url }, 26, DisplayName = "-Z, -T missing file on the second URL")]
    [DataRow(new[] { "--interface", "if!", Url }, 43, DisplayName = "refused --interface")]
    public async Task RunAsync_FailureBeforeTheTransferIsPerformed_WritesNoCookieJar(string[] arguments, int expectedExitCode)
    {
        int exitCode = await RunAsync(arguments);

        Diagnostics.Assert("exit code", expectedExitCode, exitCode);
        Diagnostics.Assert("jar written", false, fileSystem.Written.ContainsKey("jar.txt"));
        Diagnostics.Assert("hsts file written", true, fileSystem.Written.ContainsKey("hs.txt"));
        Assert.AreEqual(expectedExitCode, exitCode);
        Assert.IsFalse(fileSystem.Written.ContainsKey("jar.txt"));
        Assert.IsTrue(fileSystem.Written.ContainsKey("hs.txt"));
    }

    [TestMethod]
    public async Task RunAsync_CookieStringTooLong_WritesNoCookieJar()
    {
        int exitCode = await RunAsync(["-b", "a=" + new string('b', 8300), Url]);

        Diagnostics.Assert("exit code", 100, exitCode);
        Diagnostics.Assert("jar written", false, fileSystem.Written.ContainsKey("jar.txt"));
        Assert.AreEqual(100, exitCode);
        Assert.IsFalse(fileSystem.Written.ContainsKey("jar.txt"));
    }

    [TestMethod]
    public async Task RunAsync_TransferSkippedForItsExistingOutputFile_WritesNoCookieJar()
    {
        fileSystem.ExistingPaths.Add("up.txt");

        int exitCode = await RunAsync(["--skip-existing", "-o", "up.txt", Url]);

        Diagnostics.Assert("jar written", false, fileSystem.Written.ContainsKey("jar.txt"));
        Assert.IsFalse(fileSystem.Written.ContainsKey("jar.txt"));
        Assert.AreEqual(0, exitCode);
    }

    [TestMethod]
    public async Task RunAsync_PerformedTransferThatFails_WritesEveryCleanupFile()
    {
        int exitCode = await RunAsync([Url]);

        Diagnostics.Assert("exit code", 7, exitCode);
        Diagnostics.Assert("files written", "as.txt hs.txt jar.txt", WrittenCleanupFiles());
        Assert.AreEqual(7, exitCode);
        Assert.AreEqual("as.txt hs.txt jar.txt", WrittenCleanupFiles());
    }

    private string WrittenCleanupFiles() =>
        string.Join(' ', fileSystem.Written.Keys.Where(name => name is "jar.txt" or "hs.txt" or "as.txt").Order(StringComparer.Ordinal));

    private async Task<int> RunAsync(string[] arguments)
    {
        string[] commandLine = [.. CleanupFileOptions, .. arguments];
        Diagnostics.Arrange("command line", string.Join(" ", commandLine));

        int exitCode;
        using (Diagnostics.Phase("run"))
        {
            exitCode = await new CurlCommandRunner(
                    CreateTransferDispatch,
                    fileSystem,
                    fileSystem,
                    new MemoryStream(),
                    new MemoryStream(),
                    new MemoryStream(),
                    runsOnWindows: true,
                    outputPaths: fileSystem)
                .RunAsync(commandLine);
        }

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Act("files written", string.Join(' ', fileSystem.Written.Keys));
        return exitCode;
    }

    private static TransferDispatch CreateTransferDispatch(Cli.CommandLineOptions options)
    {
        CookieEngine? cookies = CookieEngine.FromHttpOptions(EasyOptionsFromCommandLine.HttpOf(options));
        IReadOnlyList<IProtocolHandler> handlers = EngineComposition.CreateProtocolHandlers(
            new RecordingConnector(CurlExitCode.CouldntConnect, "Failed to connect"),
            new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"),
            new PassThroughTlsProvider(),
            new LoopbackDnsResolver(),
            cookies?.HandlerStore);

        return new TransferDispatch(new ProtocolDispatcher(handlers), [], cookies);
    }
}
