using Curl.Testing;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// STD-371 (BL-6558): on the Schannel build a received fatal alert under a range that starts at TLS 1.0 and reaches TLS 1.2 or
/// above is <c>SEC_E_ILLEGAL_MESSAGE</c>, whatever the alert; any other range keeps the alert's own status. Measured with
/// <c>C:\Windows\System32\curl.exe</c> 8.23.0 against a server that sent alert 70 or 48 and closed (2026-12-09).
/// </summary>
[TestClass]
public sealed class FitnessStd371Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private const string IllegalMessage =
        "schannel: next InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.";

    private const string UnsupportedFunction =
        "schannel: next InitializeSecurityContext failed: SEC_E_UNSUPPORTED_FUNCTION (0x80090302) - The function requested is not supported";

    [TestMethod]
    [DataRow(TlsAlertDescription.ProtocolVersion, TlsVersion.Tls10, TlsVersion.SystemDefault, true)]
    [DataRow(TlsAlertDescription.ProtocolVersion, TlsVersion.Tls10, TlsVersion.Tls12, true)]
    [DataRow(TlsAlertDescription.ProtocolVersion, TlsVersion.Tls10, TlsVersion.Tls13, true)]
    [DataRow(TlsAlertDescription.UnknownCa, TlsVersion.Tls10, TlsVersion.SystemDefault, true)]
    [DataRow(TlsAlertDescription.ProtocolVersion, TlsVersion.Tls11, TlsVersion.SystemDefault, false)]
    [DataRow(TlsAlertDescription.ProtocolVersion, TlsVersion.Tls12, TlsVersion.Tls12, false)]
    [DataRow(TlsAlertDescription.ProtocolVersion, TlsVersion.SystemDefault, TlsVersion.SystemDefault, false)]
    [DataRow(TlsAlertDescription.ProtocolVersion, TlsVersion.Tls11, TlsVersion.Tls10, false)]
    public void SchannelHandBuiltHandshakeFailure_ForAFatalAlertTheServerSent_FollowsTheRangeOffered(
        TlsAlertDescription alert, TlsVersion minimum, TlsVersion maximum, bool expectIllegalMessage)
    {
        var failure = new TlsHandshakeFailure(alert, null) { Origin = TlsHandshakeFailureOrigin.AlertReceived };

        var message = TlsFailureMessages.SchannelHandBuiltHandshakeFailure(failure, minimum, maximum);

        var expected = expectIllegalMessage ? IllegalMessage : null;
        Diagnostics.Act("message", message);
        if (expected is not null)
        {
            Assert.AreEqual(expected, message);
        }
        else
        {
            Assert.AreEqual(UnsupportedFunction, message);
        }
    }
}
