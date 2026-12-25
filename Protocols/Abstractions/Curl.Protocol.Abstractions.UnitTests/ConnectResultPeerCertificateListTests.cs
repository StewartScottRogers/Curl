namespace Curl.Protocol.Abstractions;

/// <summary>Pins <see cref="ConnectResult.WithPeerCertificates" /> (ADR-1713).</summary>
[TestClass]
public sealed class ConnectResultPeerCertificateListTests
{
    [TestMethod]
    public void WithPeerCertificates_OnAFailure_AddsThemToACopy()
    {
        var failed = ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "refused");

        ConnectResult listed = failed.WithPeerCertificates([new byte[] { 1 }]);

        Assert.AreEqual(1, listed.PeerCertificates.Count);
        Assert.AreEqual("refused", listed.ErrorMessage);
        Assert.AreEqual(0, failed.PeerCertificates.Count);
    }

    [TestMethod]
    public void WithPeerCertificates_Null_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => ConnectResult.Refused("refused").WithPeerCertificates(null!));
}
