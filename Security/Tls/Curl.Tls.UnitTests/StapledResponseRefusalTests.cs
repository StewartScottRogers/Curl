using Curl.Testing;

namespace Curl.Tls;

/// <summary>
/// A stapled OCSP response the client did not ask for, or cannot decode, as each TLS library behind curl 8.24.0 treats it
/// (BL-7144, ADR-1868; over TCP BL-7282, ADR-1895).
/// </summary>
[TestClass]
public sealed class StapledResponseRefusalTests
{
    // OCSPResponse { successful, [0] { id-pkix-ocsp-basic, OCTET STRING 01 02 } }
    private const string WithoutABasicResponse = "30160A0100A011300F06092B060105050730010104020102";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AResponseNotAskedFor_IsPassedOverOnlyWhenTheSettingsIgnoreIt(bool ignores)
    {
        (Tls13HandshakeOutput output, OcspStapleOutcome? status) = Run(HandshakeDriver.DefaultSettings with { IgnoresUnrequestedOcspResponse = ignores }, StatusRequestExtension.EncodeOcspResponse([1]));

        Assert.AreEqual(ignores, output.IsComplete);
        Assert.IsNull(status);
        Assert.AreEqual(ignores ? null : TlsAlertDescription.UnsupportedExtension, output.Failure?.Alert);
        Assert.IsNull(output.Failure?.UndecodableOcspResponse);
    }

    // CertificateStatus framings, measured with curl 8.24.0 on Windows (LibreSSL) over QUIC.
    [TestMethod]
    [DataRow("0100000107", null)]
    [DataRow("01000000", null, DisplayName = "an empty response")]
    [DataRow("", TlsAlertDescription.DecodeError, DisplayName = "nothing")]
    [DataRow("01", TlsAlertDescription.DecodeError)]
    [DataRow("010000010000", TlsAlertDescription.DecodeError, DisplayName = "a byte after the response")]
    [DataRow("0100000500", TlsAlertDescription.DecodeError, DisplayName = "cut off")]
    [DataRow("0200000100", TlsAlertDescription.IllegalParameter, DisplayName = "another status type")]
    public void AStatusNotAskedFor_IsPassedOverOnlyWhenItIsFramedAsOne(string status, TlsAlertDescription? expected)
    {
        (Tls13HandshakeOutput output, _) = Run(
            HandshakeDriver.DefaultSettings with { IgnoresUnrequestedOcspResponse = true },
            new TlsExtension(TlsExtensionType.StatusRequest, Convert.FromHexString(status)));

        Assert.AreEqual(expected, output.Failure?.Alert);
        Assert.AreEqual(expected is null, output.IsComplete);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AnotherExtensionNotOffered_IsRefusedAsNoStaple(bool asksForTheStatus)
    {
        Tls13ClientSettings settings = asksForTheStatus ? AskingForTheStatus(refuses: true) : HandshakeDriver.DefaultSettings with { IgnoresUnrequestedOcspResponse = true };

        (Tls13HandshakeOutput output, _) = Run(settings, new TlsExtension((TlsExtensionType)0xFE00, []));

        Assert.AreEqual(TlsAlertDescription.UnsupportedExtension, output.Failure!.Alert);
        Assert.IsNull(output.Failure.UndecodableOcspResponse);
    }

    [TestMethod]
    [DataRow("", true, DisplayName = "empty")]
    [DataRow("01020304", true)]
    [DataRow("00", true)]
    [DataRow("30030A01", true, DisplayName = "cut off")]
    [DataRow("30050A01000500", true, DisplayName = "something else after the status")]
    [DataRow("30180A0100A013301106092B0601050507300101040201020500", true, DisplayName = "something else after the response")]
    [DataRow("30030A0103", false, DisplayName = "tryLater")]
    [DataRow("30030A01030000", false, DisplayName = "tryLater, then other bytes")]
    [DataRow("30030A0100", false, DisplayName = "successful without a response")]
    [DataRow(WithoutABasicResponse, false, DisplayName = "no BasicOCSPResponse")]
    public void AResponseAskedFor_EndsTheHandshakeOnlyWhenItIsNoOcspResponse(string response, bool refused)
    {
        TlsExtension staple = StatusRequestExtension.EncodeOcspResponse(Convert.FromHexString(response));

        (Tls13HandshakeOutput strict, _) = Run(AskingForTheStatus(refuses: true), staple);
        (Tls13HandshakeOutput lenient, OcspStapleOutcome? judged) = Run(AskingForTheStatus(refuses: false), staple);

        CollectionAssert.AreEqual(refused ? Convert.FromHexString(response) : null, strict.Failure?.UndecodableOcspResponse);
        Assert.AreEqual(refused ? TlsAlertDescription.BadCertificateStatusResponse : null, strict.Failure?.Alert);
        Assert.AreEqual(!refused, strict.IsComplete);
        Assert.IsTrue(lenient.IsComplete);
        Assert.IsFalse(judged!.IsGood);
    }

    // A status type other than ocsp(1), or none: the extension itself is wrong, not the response in it. Another type is decode_error to
    // OpenSSL (measured with curl 8.24.0, ADR-1967) and illegal_parameter to LibreSSL, as for a status not asked for.
    [TestMethod]
    [DataRow("0200000100", true, TlsAlertDescription.DecodeError, TlsMessageFault.UnsupportedStatusType)]
    [DataRow("0200000100", false, TlsAlertDescription.IllegalParameter, null)]
    [DataRow("", true, TlsAlertDescription.DecodeError, TlsMessageFault.UnsupportedStatusType)]
    [DataRow("010000010000", true, TlsAlertDescription.DecodeError, TlsMessageFault.LengthMismatch)]
    public void AMalformedStatusAskedFor_IsRefusedAsNoUndecodableResponse(string status, bool refuses, TlsAlertDescription alert, TlsMessageFault? fault)
    {
        (Tls13HandshakeOutput output, _) = Run(AskingForTheStatus(refuses), new TlsExtension(TlsExtensionType.StatusRequest, Convert.FromHexString(status)));

        Assert.AreEqual(alert, output.Failure!.Alert);
        Assert.AreEqual(fault, output.Failure.MessageFault);
        Assert.IsNull(output.Failure.UndecodableOcspResponse);
    }

    private static Tls13ClientSettings AskingForTheStatus(bool refuses) =>
        HandshakeDriver.DefaultSettings with { RequestOcspStatus = true, DefersCertificateStatusRejection = true, RefusesUndecodableOcspResponse = refuses };

    private (Tls13HandshakeOutput Output, OcspStapleOutcome? Status) Run(Tls13ClientSettings settings, TlsExtension leafExtension)
    {
        Diagnostics.Bytes("leaf extension", leafExtension.Data);
        Tls13TestServer server = new(TestServerCredential.Ed25519()) { LeafExtensions = [leafExtension] };
        using Tls13ClientHandshake client = HandshakeDriver.Client(settings);
        Tls13HandshakeOutput output = HandshakeDriver.Run(client, server);
        Diagnostics.Act("failure", output.Failure);
        return (output, client.CertificateStatus);
    }
}
