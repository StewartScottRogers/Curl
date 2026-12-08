using System.Net;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// Pins <see cref="ConnectResult.WithErrorMessage(string)" /> and the default of
/// <see cref="ConnectTarget.TlsDisplayHost" /> (STD-346).
/// </summary>
[TestClass]
public sealed class ConnectResultErrorMessageTests
{
    [TestMethod]
    public void WithErrorMessage_FailedResult_ReplacesOnlyTheMessage()
    {
        var failed = ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "before")
            .WithEndPointsBeforeFailure(new IPEndPoint(IPAddress.Loopback, 1), new IPEndPoint(IPAddress.Loopback, 2));

        var renamed = failed.WithErrorMessage("after");

        Assert.AreEqual("after", renamed.ErrorMessage);
        Assert.AreEqual("before", failed.ErrorMessage);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, renamed.ExitCode);
        Assert.AreEqual(failed.RemoteEndPointBeforeFailure, renamed.RemoteEndPointBeforeFailure);
    }

    [TestMethod]
    public void TlsDisplayHost_Unset_IsNull() =>
        Assert.IsNull(new ConnectTarget("example.test", 443, UseTls: true).TlsDisplayHost);
}
