namespace Curl.Networking;

/// <summary>
/// CGR-292 (BL-3821), STD-502: the OpenSSL build's missing close_notify text is curl 8.24.0's own wording, which
/// names no OpenSSL version; curl 8.23.0 printed <c>SSL_read</c>'s error string with the Linux reference build's 3.5.5.
/// </summary>
[TestClass]
public sealed class Cgr292Tests
{
    [TestMethod]
    public void MissingCloseNotify_OpenSslBuild_IsCurl824sOwnText()
    {
        Assert.AreEqual(
            "Unexpected TLS EOF (missing close_notify)",
            TlsFailureMessages.MissingCloseNotify(matchesSchannelBuild: false));
    }
}
