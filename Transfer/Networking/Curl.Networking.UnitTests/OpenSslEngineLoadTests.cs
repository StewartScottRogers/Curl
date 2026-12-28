using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>When <c>--engine</c> fails a TLS connection, and with what (BL-7532).</summary>
[TestClass]
public sealed class OpenSslEngineLoadTests
{
    [TestMethod]
    [DataRow("bogus", CurlExitCode.SslEngineNotFound, OpenSslEngineLoad.EngineNotFoundMessage)]
    [DataRow("dynamic", CurlExitCode.SslEngineInitFailed, OpenSslEngineLoad.DynamicEngineFailedMessage)]
    public void Failure_ANamedEngineInTheOpenSslBuild_IsCurls(string engine, CurlExitCode exitCode, string message) =>
        Assert.AreEqual((exitCode, message), OpenSslEngineLoad.Failure(engine, matchesSchannelBuild: false));

    [TestMethod]
    [DataRow(null, false)]
    [DataRow(null, true)]
    [DataRow("bogus", true)]
    public void Failure_NoEngineOrTheSchannelBuild_IsNone(string? engine, bool matchesSchannelBuild) =>
        Assert.IsNull(OpenSslEngineLoad.Failure(engine, matchesSchannelBuild));
}
