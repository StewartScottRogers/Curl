using Curl.Testing;

namespace Curl.Protocol.Abstractions;

/// <summary>Pins <see cref="ConnectResult.WithFirstAttempt" />, how a race through a proxy ends when both attempts fail (BL-7603).</summary>
[TestClass]
public sealed class ConnectResultFirstAttemptTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void WithFirstAttempt_TakesTheGivenExitCodeAndConnectionCountAndAddsTheReplyBytes()
    {
        var first = ConnectResult.Failed(CurlExitCode.RecvError, "first", null, proxyConnectResponseCode: 200, proxyConnectHeaderBytes: 52);
        var second = ConnectResult.Failed(CurlExitCode.SslConnectError, "second", null, connectionNumber: 3, proxyConnectResponseCode: 403, proxyConnectHeaderBytes: 44);

        var ended = second.WithFirstAttempt(first, CurlExitCode.RecvError, 2);

        Assert.AreEqual((CurlExitCode.RecvError, "second", 96L, 2), (ended.ExitCode, ended.ErrorMessage, ended.ProxyConnectHeaderBytes, ended.BothAttemptsConnectionCount));
        Assert.AreEqual((3L, 403), (ended.ConnectionNumber, ended.ProxyConnectResponseCode));
        Assert.AreEqual((CurlExitCode.SslConnectError, 44L, (int?)null), (second.ExitCode, second.ProxyConnectHeaderBytes, second.BothAttemptsConnectionCount));
    }

    /// <summary>The engine adds every recorded reply's bytes to a report with no reply status, so the first's must not be on it too.</summary>
    [TestMethod]
    [DataRow(200, 0, 0L, 0L, DisplayName = "a limit ended the second attempt, whose reply it does not carry")]
    [DataRow(200, 0, 23L, 23L, DisplayName = "the second attempt's reply had no status line")]
    [DataRow(0, 0, 23L, 75L, DisplayName = "neither reply had a status line")]
    [DataRow(0, 200, 23L, 75L, DisplayName = "the first attempt's reply had no status line")]
    public void WithFirstAttempt_AddsTheReplyBytesTheEngineDoesNotAdd(int firstStatus, int secondStatus, long secondBytes, long expected)
    {
        var first = ConnectResult.Failed(CurlExitCode.OperationTimedOut, "first", null, proxyConnectResponseCode: firstStatus, proxyConnectHeaderBytes: 52);
        var second = ConnectResult.Failed(CurlExitCode.OperationTimedOut, "second", null, proxyConnectResponseCode: secondStatus, proxyConnectHeaderBytes: secondBytes);

        var ended = second.WithFirstAttempt(first, CurlExitCode.RecvError, 2);

        Diagnostics.Assert("reply bytes", expected, ended.ProxyConnectHeaderBytes);
        Assert.AreEqual(expected, ended.ProxyConnectHeaderBytes);
    }
}
