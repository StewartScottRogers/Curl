using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Fitness finding EXT-294 (BL-7186, ADR-1833), the whole command line: <c>--checksum</c> leaves <c>--retry</c> retrying a 503.
/// </summary>
[TestClass]
public sealed class FitnessExt294CommandLineTests
{
    // SHA-256 of "hello\n".
    private const string Sha256OfHelloLine = "sha256:5891b5b522d5df086d0ff0b110fbd9d21bb4fc7163af34d08286a2e846f6be03";

    [TestMethod]
    public async Task RunAsync_A503ThenTheRightBodyUnderChecksumAndRetry_RetriesAndSucceeds()
    {
        var standardOutput = new MemoryStream();
        var standardError = new MemoryStream();
        var server = new ScriptedConnector(
        [
            Encoding.Latin1.GetBytes("HTTP/1.1 503 Service Unavailable\r\nContent-Length: 4\r\n\r\nbusy"),
            Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 6\r\n\r\nhello\n"),
        ]);

        var exitCode = await CurlComposition.CreateRunner(
                standardOutput,
                standardError,
                new MemoryStream(),
                server,
                new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"))
            .RunAsync(["-sS", "--retry", "2", "--retry-delay", "1", "--checksum", Sha256OfHelloLine, "http://127.0.0.1:18611/f", "-w", "%{http_code} r=%{num_retries}"]);

        Assert.AreEqual(0, exitCode, Encoding.UTF8.GetString(standardError.ToArray()));
        Assert.EndsWith("hello\n200 r=1", Encoding.UTF8.GetString(standardOutput.ToArray()));
    }
}
