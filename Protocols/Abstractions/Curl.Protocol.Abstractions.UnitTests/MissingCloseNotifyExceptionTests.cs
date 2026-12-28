using Curl.Testing;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// Pins <see cref="MissingCloseNotifyException" />: it carries the message it was built with
/// and is an <see cref="IOException" />, so a caller that catches only that still sees it.
/// </summary>
[TestClass]
public sealed class MissingCloseNotifyExceptionTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void Constructor_CarriesTheMessageAndIsAnIOException()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("message", "schannel: server closed abruptly (missing close_notify)");

        var exception = new MissingCloseNotifyException("schannel: server closed abruptly (missing close_notify)");

        diagnostics.Act("message", exception.Message);
        diagnostics.Act("is IOException", exception is IOException);
        diagnostics.Diff("message", "schannel: server closed abruptly (missing close_notify)", exception.Message);
        Assert.AreEqual("schannel: server closed abruptly (missing close_notify)", exception.Message);
        Assert.IsInstanceOfType<IOException>(exception);
    }

    [TestMethod]
    public void ExitCode_IsRecvErrorUnlessNamed()
    {
        Assert.AreEqual(CurlExitCode.RecvError, new MissingCloseNotifyException("x").ExitCode);
        Assert.AreEqual(CurlExitCode.SslConnectError, new MissingCloseNotifyException("x") { ExitCode = CurlExitCode.SslConnectError }.ExitCode);
    }

    [TestMethod]
    public void IsEndWithoutCloseNotify_IsFalseUnlessNamed()
    {
        Assert.IsFalse(new MissingCloseNotifyException("x").IsEndWithoutCloseNotify);
        Assert.IsTrue(new MissingCloseNotifyException("x") { IsEndWithoutCloseNotify = true }.IsEndWithoutCloseNotify);
    }

    [TestMethod]
    public void ReceiveFailure_OfAMissingCloseNotify_IsItsMessageOnEveryPlatform()
    {
        var failure = new MissingCloseNotifyException("Unexpected TLS EOF (missing close_notify)");

        Assert.AreEqual(failure.Message, CurlSocketErrorText.ReceiveFailure(failure));
        Assert.AreEqual(failure.Message, CurlSocketErrorText.ReceiveFailure(failure, isWindows: true));
        Assert.AreEqual(failure.Message, CurlSocketErrorText.ReceiveFailure(failure, isWindows: false));
    }
}
