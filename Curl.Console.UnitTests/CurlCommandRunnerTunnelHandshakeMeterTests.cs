using System.Text;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins the progress meter of a transfer that fails in an HTTP proxy's CONNECT tunnel before it
/// starts: the header lines and the zero row, then curl's error line with no newline between
/// them, as curl 8.21.0 to 8.23.0 write them for <c>https</c> and <c>imaps</c> alike (measured on
/// Windows, BL-6131).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerTunnelHandshakeMeterTests
{
    private const string Meter =
        "  % Total    % Received % Xferd  Average Speed  Time    Time    Time   Current\n"
        + "                                 Dload  Upload  Total   Spent   Left   Speed\n"
        + "\r  0      0   0      0   0      0      0      0                              0";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("https://127.0.0.1:23992/", CurlExitCode.SslConnectError, "TLS connect error", DisplayName = "https, handshake failed")]
    [DataRow("imaps://127.0.0.1:23992/", CurlExitCode.SslConnectError, "TLS connect error", DisplayName = "imaps, handshake failed")]
    [DataRow("https://127.0.0.1:23990/", CurlExitCode.OperationTimedOut, "Connection timed out after 1000 milliseconds", DisplayName = "https, handshake timed out")]
    [DataRow("imaps://127.0.0.1:23990/", CurlExitCode.OperationTimedOut, "Connection timed out after 1000 milliseconds", DisplayName = "imaps, handshake timed out")]
    public async Task RunAsync_HandshakeFailsInsideTheTunnel_WritesTheErrorStraightAfterTheZeroRow(string url, CurlExitCode failure, string message)
    {
        (int exitCode, string standardError) = await RunAsync(ConnectResult.Failed(failure, message, null, 0, 200), "-o", "/dev/null", "-p", "-x", "127.0.0.1:23010", url);

        string expected = $"{Meter}curl: ({(int)failure}) {message}\n";
        Diagnostics.Assert("exit code", (int)failure, exitCode);
        Diagnostics.Diff("stderr", expected, standardError);
        Assert.AreEqual((int)failure, exitCode);
        Assert.AreEqual(expected, standardError);
    }

    [TestMethod]
    [DataRow("https://127.0.0.1:23992/")]
    [DataRow("imaps://127.0.0.1:23992/")]
    public async Task RunAsync_HandshakeFailsWithNoTunnel_WritesNoMeter(string url)
    {
        (int exitCode, string standardError) = await RunAsync(ConnectResult.Failed(CurlExitCode.SslConnectError, "TLS connect error"), "-o", "/dev/null", url);

        Diagnostics.Assert("exit code", 35, exitCode);
        Diagnostics.Diff("stderr", "curl: (35) TLS connect error\n", standardError);
        Assert.AreEqual(35, exitCode);
        Assert.AreEqual("curl: (35) TLS connect error\n", standardError);
    }

    [TestMethod]
    [DataRow("https://127.0.0.1:23992/")]
    [DataRow("imaps://127.0.0.1:23992/")]
    public async Task RunAsync_HandshakeFailsInsideTheTunnelUnderSilent_WritesNothing(string url)
    {
        (int exitCode, string standardError) = await RunAsync(ConnectResult.Failed(CurlExitCode.SslConnectError, "TLS connect error", null, 0, 200), "-s", "-o", "/dev/null", "-p", "-x", "127.0.0.1:23010", url);

        Diagnostics.Assert("exit code", 35, exitCode);
        Diagnostics.Diff("stderr", string.Empty, standardError);
        Assert.AreEqual(35, exitCode);
        Assert.AreEqual(string.Empty, standardError);
    }

    private async Task<(int ExitCode, string StandardError)> RunAsync(ConnectResult connectResult, params string[] arguments)
    {
        using MemoryStream standardOutput = new();
        using MemoryStream standardError = new();
        using MemoryStream standardInput = new();
        Diagnostics.ArrangeCommandLine(arguments);

        int exitCode = await CurlComposition
            .CreateRunner(
                standardOutput,
                standardError,
                standardInput,
                new FailingConnector(connectResult),
                new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"),
                writesProgressMeter: true)
            .RunAsync(arguments);

        return (exitCode, Encoding.Latin1.GetString(standardError.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    private sealed class FailingConnector(ConnectResult result) : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            ValueTask.FromResult(result);
    }
}
