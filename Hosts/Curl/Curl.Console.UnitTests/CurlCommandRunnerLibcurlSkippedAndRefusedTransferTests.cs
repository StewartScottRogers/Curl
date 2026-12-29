using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// The <c>--libcurl</c> source of a transfer <c>--skip-existing</c> skipped and of one the <c>--httpsig-*</c>
/// checks refused, as curl 8.24.0 writes it (measured 2026-12-28, BL-7519).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerLibcurlSkippedAndRefusedTransferTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task RunAsync_SkippedExistingOutputFile_WritesItsOptionsWithoutThePerformCall()
    {
        InMemoryFileSystem fileSystem = new();
        fileSystem.ExistingPaths.Add("there.txt");

        (int exitCode, string output) = await RunAsync(fileSystem, "-s", "--skip-existing", "-o", "there.txt", "--libcurl", "-", "file:///dir/x");

        Assert.AreEqual(0, exitCode);
        Assert.Contains("CURLOPT_URL", output);
        Assert.DoesNotContain("curl_easy_perform", output);
    }

    [TestMethod]
    public async Task RunAsync_SignedTransfer_WritesItsKey()
    {
        (int exitCode, string output) = await RunAsync(new InMemoryFileSystem(), "-s", "--httpsig-key", "aabb", "--httpsig-keyid", "k", "--libcurl", "-", "http://127.0.0.1:1/x");

        Assert.AreEqual(1, exitCode);
        Assert.Contains("CURLOPT_HTTPSIG_KEY, \"aabb\");", output);
    }

    [TestMethod]
    public async Task RunAsync_SignatureWithoutAKey_StopsTheSourceAtItsOptions()
    {
        (int exitCode, string output) = await RunAsync(new InMemoryFileSystem(), "-s", "--httpsig-headers", "a", "--libcurl", "-", "http://127.0.0.1:1/x");

        Assert.AreEqual(2, exitCode);
        Assert.Contains("CURLOPT_USERAGENT", output);
        Assert.DoesNotContain("CURLOPT_MAXREDIRS", output);
        Assert.DoesNotContain("curl_easy_perform", output);
    }

    [TestMethod]
    public async Task RunAsync_SignatureWithoutAKeyForAnFtpUrl_PerformsTheTransfer()
    {
        (int exitCode, string output) = await RunAsync(new InMemoryFileSystem(), "-s", "--httpsig-headers", "a", "--libcurl", "-", "ftp://127.0.0.1:1/x");

        Assert.AreEqual(0, exitCode);
        Assert.Contains("curl_easy_perform", output);
    }

    private async Task<(int ExitCode, string Output)> RunAsync(InMemoryFileSystem fileSystem, params string[] arguments)
    {
        using MemoryStream standardOutput = new();
        using MemoryStream standardError = new();
        using MemoryStream standardInput = new();
        ProtocolDispatcher dispatcher = new([RecordingProtocolHandler.WritingPath("file"), RecordingProtocolHandler.WritingPath("ftp")]);
        CurlCommandRunner runner = new(_ => new TransferDispatch(dispatcher), fileSystem, fileSystem, standardOutput, standardError, standardInput, true, outputPaths: fileSystem);

        int exitCode = await runner.RunAsync(arguments);

        string output = Encoding.UTF8.GetString(standardOutput.ToArray());
        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Act("standard output", output);
        return (exitCode, output);
    }
}
