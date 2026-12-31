using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary><c>%{conn_id}</c> of an exit 3 that comes after the connect (BL-7673).</summary>
[TestClass]
public sealed class CurlCommandRunnerRefusedAfterConnectIdTests
{
    [TestMethod]
    [DataRow(1, "0")]
    [DataRow(0, "-1")]
    public async Task RunAsync_UrlMalformatResult_NumbersTheConnectionOnlyWhenOneWasOpened(int connections, string expected)
    {
        // curl 8.24.0 --login-options AUTH=+LOGIN pop3://...: exit 3 after the connect, conn_id 0 and num_connects 1.
        using MemoryStream standardOutput = new();
        using MemoryStream standardError = new();

        int exitCode = await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([new RefusingHandler(connections)])),
                new InMemoryFileSystem(),
                new InMemoryFileSystem(),
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: false)
            .RunAsync(["-s", "-w", "%{conn_id}", "http://127.0.0.1:18110/1"]);

        Assert.AreEqual((int)CurlExitCode.UrlMalformat, exitCode);
        Assert.AreEqual(expected, System.Text.Encoding.ASCII.GetString(standardOutput.ToArray()));
    }

    private sealed class RefusingHandler(int connections) : IProtocolHandler
    {
        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["http"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context) => ValueTask.FromResult(
            TransferResult.Failure(CurlExitCode.UrlMalformat, "URL using bad/illegal format or missing URL") with
            {
                Report = new TransferReport { ConnectionCount = connections },
            });
    }
}
