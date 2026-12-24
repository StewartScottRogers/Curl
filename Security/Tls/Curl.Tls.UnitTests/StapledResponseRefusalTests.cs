using Curl.Testing;

namespace Curl.Tls;

/// <summary>
/// A stapled OCSP response the client did not ask for, or cannot decode, as each TLS library behind curl 8.24.0 treats it over QUIC
/// (BL-7144, ADR-1868).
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
        Assert.AreEqual(!ignores, output.Failure?.StapledResponseRefused ?? false);
    }

    [TestMethod]
    public void AnotherExtensionNotOffered_IsRefusedAsNoStaple()
    {
        (Tls13HandshakeOutput output, _) = Run(HandshakeDriver.DefaultSettings with { IgnoresUnrequestedOcspResponse = true }, new TlsExtension((TlsExtensionType)0xFE00, []));

        Assert.AreEqual(TlsAlertDescription.UnsupportedExtension, output.Failure!.Alert);
        Assert.IsFalse(output.Failure.StapledResponseRefused);
    }

    [TestMethod]
    public void AnotherExtensionNotOffered_BesideAStapleAskedFor_IsRefusedAsNoStaple()
    {
        (Tls13HandshakeOutput output, _) = Run(AskingForTheStatus(refuses: true), new TlsExtension((TlsExtensionType)0xFE00, []));

        Assert.AreEqual(TlsAlertDescription.UnsupportedExtension, output.Failure!.Alert);
        Assert.IsFalse(output.Failure.StapledResponseRefused);
    }

    [TestMethod]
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

        Assert.AreEqual(refused, strict.Failure?.StapledResponseRefused ?? false);
        Assert.AreEqual(refused ? TlsAlertDescription.BadCertificateStatusResponse : null, strict.Failure?.Alert);
        Assert.AreEqual(!refused, strict.IsComplete);
        Assert.IsTrue(lenient.IsComplete);
        Assert.IsFalse(judged!.IsGood);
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
