using System.Text;
using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins BL-7682: under <c>-Z --skip-existing</c> a skipped transfer takes no <c>%{xfer_id}</c>, so the running
/// transfers count from 0 without it, as curl 8.24.0 does (measured 2026-12-30: skip-first gives
/// <c>id=0</c>, <c>id=1</c> for the other two, then <c>id=-1</c>).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerParallelSkipExistingTransferIdTests
{
    private const string Url = "http://127.0.0.1:22000/a";

    private readonly InMemoryFileSystem files = new();

    private readonly MemoryStream standardOutput = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task RunAsync_ParallelSkipExistingFirstUrlSkipped_NumbersTheNextTransferZero()
    {
        files.ExistingPaths.Add("x.txt");

        string stdout = await RunAsync("-o", "x.txt", Url, "-o", "y.txt", Url);

        Diagnostics.Diff("stdout", "1 0\n0 -1\n", stdout);
        Assert.AreEqual("1 0\n0 -1\n", stdout);
    }

    [TestMethod]
    public async Task RunAsync_ParallelSkipExistingSeveralSkippedOneAtATime_NumbersOnlyTheRunningTransfers()
    {
        files.ExistingPaths.Add("x.txt");

        string stdout = await RunAsync(
            "--parallel-max", "1",
            "-o", "x.txt", Url, "-o", "x.txt", Url, "-o", "y.txt", Url, "-o", "x.txt", Url, "-o", "z.txt", Url);

        Diagnostics.Diff("stdout", "2 0\n4 1\n0 -1\n1 -1\n3 -1\n", stdout);
        Assert.AreEqual("2 0\n4 1\n0 -1\n1 -1\n3 -1\n", stdout);
    }

    [TestMethod]
    public async Task RunAsync_ParallelSkipExistingUrlThatCannotBeParsed_StillRunsTheNextTransfer()
    {
        files.ExistingPaths.Add("x.txt");

        string stdout = await RunAsync("-o", "x.txt", "http://127.0.0.1:99999999/", "-o", "y.txt", Url);

        StringAssert.Contains(stdout, "1 ");
    }

    private async Task<string> RunAsync(params string[] urlArguments)
    {
        string[] arguments = ["-Z", "--parallel-immediate", "-s", "--skip-existing", "-w", "%{urlnum} %{xfer_id}\\n", .. urlArguments];
        Diagnostics.Arrange("arguments", string.Join(' ', arguments));

        int exitCode = await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([new OkHandler()])),
                files,
                files,
                standardOutput,
                new MemoryStream(),
                new MemoryStream(),
                runsOnWindows: false,
                outputPaths: files)
            .RunAsync(arguments);
        string stdout = Encoding.UTF8.GetString(standardOutput.ToArray());
        Diagnostics.Act("exit code, stdout", $"{exitCode} [{stdout}]");
        return stdout;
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
