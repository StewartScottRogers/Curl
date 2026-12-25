using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;

namespace Curl.Quic;

/// <summary>A client key that asks for a longer salt than TLS signs with, as curl 8.24.0 reports it over HTTP/3 (BL-7258, ADR-1889).</summary>
[TestClass]
public sealed class QuicHandshakeFailuresClientKeySaltTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void FromTls_ClientKeyRequiresLongerSalt_IsExit60WithNoReason()
    {
        TlsHandshakeFailure refused = new(TlsAlertDescription.InternalError, null) { ClientKeyRequiresLongerSalt = true };

        QuicHandshakeFailure failure = QuicHandshakeFailures.FromTls(refused);

        TestDiagnostics.For(TestContext).Assert("exit code", CurlExitCode.PeerFailedVerification, failure.ExitCode);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, failure.ExitCode);
        Assert.AreEqual(string.Empty, failure.Message);
        Assert.IsTrue(failure.EndsWithFailedToConnect);
        Assert.AreSame(refused, failure.TlsFailure);
    }
}
