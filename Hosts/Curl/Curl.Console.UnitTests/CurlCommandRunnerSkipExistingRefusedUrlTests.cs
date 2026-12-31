using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins BL-7683: <c>--skip-existing</c> skips a transfer whose output file exists before its URL, <c>--resolve</c>
/// entries or <c>-T</c> file are looked at, as curl 8.24.0 does (measured 2026-12-30): exit 0, <c>%{xfer_id}</c> -1,
/// nothing on standard error.
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerSkipExistingRefusedUrlTests
{
    private const string Url = "http://127.0.0.1:22000/a";

    private const string RefusedUrl = "http://127.0.0.1:99999999/";

    private const string Format = "%{urlnum} %{xfer_id} %{exitcode}\\n";

    private readonly InMemoryFileSystem files = new();

    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestInitialize]
    public void Initialize() => files.ExistingPaths.Add("x.txt");

    [TestMethod]
    [DataRow(new[] { RefusedUrl }, DisplayName = "port 99999999")]
    [DataRow(new[] { "--disallow-username-in-url", "http://u@127.0.0.1:1/" }, DisplayName = "user name disallowed")]
    [DataRow(new[] { "http://exa mple/" }, DisplayName = "bad hostname")]
    [DataRow(new[] { "--resolve", "bad", Url }, DisplayName = "malformed --resolve")]
    [DataRow(new[] { "-T", "nothere", Url }, DisplayName = "-T file that cannot be opened")]
    [DataRow(new[] { "-F", "a=1", RefusedUrl }, DisplayName = "-F with a refused URL")]
    [DataRow(new[] { "--create-dirs", RefusedUrl }, DisplayName = "--create-dirs")]
    public async Task RunAsync_SkipExistingOutputFileThere_SkipsWhatLibcurlWouldRefuse(string[] arguments)
    {
        int exitCode = await RunAsync(["-sS", "-o", "x.txt", .. arguments]);

        AssertRun(exitCode, 0, "0 -1 0\n", string.Empty);
    }

    [TestMethod]
    [DataRow(new[] { "--disallow-username-in-url", "-O", "http://u@127.0.0.1:1/x.txt" }, DisplayName = "-O, user name disallowed")]
    [DataRow(new[] { "-T", "nothere", "-O", "http://127.0.0.1:1/x.txt" }, DisplayName = "-O and -T that cannot be opened")]
    public async Task RunAsync_SkipExistingRemoteNameThere_Skips(string[] arguments)
    {
        int exitCode = await RunAsync(["-sS", .. arguments]);

        AssertRun(exitCode, 0, "0 -1 0\n", string.Empty);
    }

    [TestMethod]
    [DataRow(RefusedUrl, "[]", DisplayName = "URL curl cannot parse")]
    [DataRow(Url, "[http://127.0.0.1:22000/a]", DisplayName = "URL curl can parse")]
    public async Task RunAsync_SkipExisting_PrintsTheEffectiveUrlOnlyWhenItParses(string url, string expected)
    {
        int exitCode = await RunAsync(["-sS", "-o", "x.txt", "-w", "[%{url_effective}]", url]);

        AssertRun(exitCode, 0, expected, string.Empty);
    }

    [TestMethod]
    public async Task RunAsync_SkipExistingFormFileThatCannotBeOpened_StillFails()
    {
        int exitCode = await RunAsync(["-s", "-o", "x.txt", "-F", "a=@nothere", RefusedUrl]);

        Assert.AreEqual(26, exitCode);
    }

    [TestMethod]
    public async Task RunAsync_SkipExistingQueryThatCannotBeSet_StillFails()
    {
        int exitCode = await RunAsync(["-s", "-o", "x.txt", "--url-query", "a=1", RefusedUrl]);

        Assert.AreEqual(3, exitCode);
    }

    [TestMethod]
    public async Task RunAsync_SkipExistingToStandardOutput_Transfers()
    {
        int exitCode = await RunAsync(["-s", "-w", "[%{xfer_id}]", Url]);

        AssertRun(exitCode, 0, "\u0001[0]", string.Empty);
    }

    [TestMethod]
    [DataRow(new[] { "-O", RefusedUrl + "x.txt" }, DisplayName = "serial")]
    [DataRow(new[] { "-Z", "-O", RefusedUrl + "x.txt" }, DisplayName = "-Z")]
    public async Task RunAsync_SkipExistingRemoteNameOfAUrlThatCannotBeParsed_RefusesTheUrl(string[] arguments)
    {
        int exitCode = await RunAsync(["-s", .. arguments]);

        Assert.AreEqual(3, exitCode);
    }

    [TestMethod]
    public async Task RunAsync_SkipExistingFileAbsent_RefusesTheUrl()
    {
        int exitCode = await RunAsync(["-s", "-o", "y.txt", RefusedUrl]);

        Assert.AreEqual(3, exitCode);
    }

    [TestMethod]
    public async Task RunAsync_SkipExistingRefusedUrlFirst_NumbersTheNextTransferZero()
    {
        int exitCode = await RunAsync(["-s", "-o", "x.txt", RefusedUrl, "-o", "y.txt", Url]);

        AssertRun(exitCode, 0, "0 -1 0\n1 0 0\n", string.Empty);
    }

    [TestMethod]
    [DataRow(new[] { RefusedUrl }, DisplayName = "port 99999999")]
    [DataRow(new[] { "--disallow-username-in-url", "http://u@127.0.0.1:1/" }, DisplayName = "user name disallowed")]
    [DataRow(new[] { "-T", "nothere", Url }, DisplayName = "-T file that cannot be opened")]
    [DataRow(new[] { "--fail-early", RefusedUrl }, DisplayName = "--fail-early")]
    public async Task RunAsync_ParallelSkipExistingRefused_SkipsAndNumbersTheNextTransferZero(string[] arguments)
    {
        int exitCode = await RunAsync(["-Z", "--parallel-immediate", "-s", "-o", "x.txt", .. arguments, "-o", "y.txt", Url]);

        AssertRun(exitCode, 0, "1 0 0\n0 -1 0\n", string.Empty);
    }

    private void AssertRun(int exitCode, int expectedExitCode, string expectedOutput, string expectedError)
    {
        string output = Encoding.UTF8.GetString(standardOutput.ToArray());
        string error = Encoding.UTF8.GetString(standardError.ToArray());
        Diagnostics.Diff("stdout", expectedOutput, output);
        Assert.AreEqual(expectedOutput, output);
        Assert.AreEqual(expectedError, error);
        Assert.AreEqual(expectedExitCode, exitCode);
    }

    private async Task<int> RunAsync(string[] arguments)
    {
        string[] commandLine = ["--skip-existing", "-w", Format, .. arguments];
        Diagnostics.Arrange("arguments", string.Join(' ', commandLine));

        int exitCode = await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([new OkHandler()])),
                files,
                files,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: false,
                outputPaths: files)
            .RunAsync(commandLine);
        Diagnostics.Act("exit code", exitCode);
        return exitCode;
    }

    private sealed class OkHandler : IProtocolHandler
    {
        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["http"];

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            await context.Output.WriteAsync(new byte[] { 1 }, context.CancellationToken);
            return TransferResult.Success(1);
        }
    }
}
