using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;

namespace Curl.Quic;

/// <summary>A client certificate chain the client refuses to send, as curl 8.24.0 reports it over HTTP/3 (BL-7118, ADR-1735).</summary>
[TestClass]
public sealed class QuicHandshakeFailuresClientChainTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void FromTls_ClientCertificateChainRefused_IsExit60WithNoReason()
    {
        TlsHandshakeFailure refused = new(TlsAlertDescription.InternalError, null) { ClientCertificateChainRefused = true };

        QuicHandshakeFailure failure = QuicHandshakeFailures.FromTls(refused);

        TestDiagnostics.For(TestContext).Assert("exit code", CurlExitCode.PeerFailedVerification, failure.ExitCode);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, failure.ExitCode);
        Assert.AreEqual(string.Empty, failure.Message);
        Assert.IsTrue(failure.EndsWithFailedToConnect);
        Assert.AreSame(refused, failure.TlsFailure);
    }
}
