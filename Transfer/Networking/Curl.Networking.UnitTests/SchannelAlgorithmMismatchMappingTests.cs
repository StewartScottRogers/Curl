using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Pins the Schannel build's exit 35 text for a server that answers with a version below the
/// client's minimum (STD-283, BL-6394): <c>SEC_E_ALGORITHM_MISMATCH</c>, as curl 8.23.0 printed
/// for <c>--tlsv1.1 --tls-max 1.1</c> and <c>--tlsv1.1 --tls-max 1.2</c> against
/// <c>openssl s_server -tls1</c>. Every other failure keeps the line the neighbouring tests pin.
/// </summary>
[TestClass]
public sealed class SchannelAlgorithmMismatchMappingTests
{
    private const string AlgorithmMismatch =
        "schannel: next InitializeSecurityContext failed: SEC_E_ALGORITHM_MISMATCH (0x80090331) - The client and server cannot communicate, because they do not possess a common algorithm.";

    private const string HandshakeNotReceived = "schannel: failed to receive handshake, SSL/TLS connection failed";

    [TestMethod]
    [DataRow(TlsVersion.Tls11, TlsVersion.Tls11)]
    [DataRow(TlsVersion.Tls11, TlsVersion.Tls12)]
    [DataRow(TlsVersion.Tls12, TlsVersion.Tls12)]
    [DataRow(TlsVersion.Tls10, TlsVersion.Tls11)]
    public void SchannelHandBuiltHandshakeFailure_ServerVersionBelowTheMinimum_IsAlgorithmMismatch(TlsVersion minimumVersion, TlsVersion maximumVersion)
    {
        var failure = new TlsHandshakeFailure(TlsAlertDescription.ProtocolVersion, null) { ServerChoseVersionBelowMinimum = true };

        var message = TlsFailureMessages.SchannelHandBuiltHandshakeFailure(failure, minimumVersion, maximumVersion);

        Assert.AreEqual(AlgorithmMismatch, message);
    }

    [TestMethod]
    public void SchannelHandBuiltHandshakeFailure_ClientAlertWithoutAServerVersionBelowTheMinimum_StaysHandshakeNotReceived()
    {
        var failure = new TlsHandshakeFailure(TlsAlertDescription.ProtocolVersion, null);

        var message = TlsFailureMessages.SchannelHandBuiltHandshakeFailure(failure, TlsVersion.Tls11, TlsVersion.Tls11);

        Assert.AreEqual(HandshakeNotReceived, message);
    }

    [TestMethod]
    public void SchannelHandBuiltHandshakeFailure_ServerClosedTheTransport_StaysHandshakeNotReceived()
    {
        var failure = new TlsHandshakeFailure(TlsAlertDescription.CloseNotify, null) { Origin = TlsHandshakeFailureOrigin.TransportClosed };

        var message = TlsFailureMessages.SchannelHandBuiltHandshakeFailure(failure, TlsVersion.Tls11, TlsVersion.Tls12);

        Assert.AreEqual(HandshakeNotReceived, message);
    }
}
