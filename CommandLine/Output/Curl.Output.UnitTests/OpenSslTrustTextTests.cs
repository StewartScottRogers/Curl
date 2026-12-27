using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Output;

/// <summary>
/// Pins <see cref="OpenSslTrustText"/> to <c>ossl_load_trust_anchors</c> in curl 8.21.0's
/// <c>lib/vtls/openssl.c</c> for the sources the measured exchanges in BL-405's Notes do not use.
/// </summary>
[TestClass]
public sealed class OpenSslTrustTextTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void Lines_BlobAndFile_BlobOverridesTheFile()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        string[] expected = ["SSL Trust Anchors:", "  CA Blob from configuration", "  CApath: /d"];
        diagnostics.Arrange("trust", "VerifiesPeer, CA blob, file /f.pem, directory /d");

        var actual = OpenSslTrustText.Lines(new TlsTrustEvent
        {
            VerifiesPeer = true,
            HasCaCertificateBlob = true,
            CaCertificateFile = "/f.pem",
            CaCertificateDirectory = "/d",
        }).ToArray();

        Report(diagnostics, expected, actual);
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void Lines_DirectoryOnly_NamesOnlyTheDirectory()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        string[] expected = ["SSL Trust Anchors:", "  CApath: /d"];
        diagnostics.Arrange("trust", "VerifiesPeer, directory /d");

        var actual = OpenSslTrustText.Lines(new TlsTrustEvent { VerifiesPeer = true, CaCertificateDirectory = "/d" }).ToArray();

        Report(diagnostics, expected, actual);
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void Lines_NoSource_SaysNoTrustAnchorsAreConfigured()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        string[] expected = ["SSL Trust Anchors:", "  no trust anchors configured"];
        diagnostics.Arrange("trust", "VerifiesPeer only");

        var actual = OpenSslTrustText.Lines(new TlsTrustEvent { VerifiesPeer = true }).ToArray();

        Report(diagnostics, expected, actual);
        CollectionAssert.AreEqual(expected, actual);
    }

    // STD-549 (ADR-1998): an origin that shares its HTTPS proxy's anchors prints them no second time, but its cipher lines still.
    [TestMethod]
    public void Lines_AnchorsAlreadyNamed_AreTheCipherLinesAlone()
    {
        var trust = new TlsTrustEvent { VerifiesPeer = true, CaCertificateFile = "/f.pem", CipherSelection = "A", TrustAnchorsAlreadyNamed = true };

        CollectionAssert.AreEqual(new[] { "Cipher selection: A" }, OpenSslTrustText.Lines(trust).ToArray());
    }

    // STD-372: curl's ossl_init_ssl words --ciphers and --tls13-ciphers before the trust lines.
    [TestMethod]
    public void Lines_CipherSelections_PrecedeTheTrustLines()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        string[] expected = ["Cipher selection: ECDHE-ECDSA-AES128-GCM-SHA256", "TLS 1.3 cipher selection: TLS_AES_128_GCM_SHA256", "SSL Trust: peer verification disabled"];
        diagnostics.Arrange("trust", "peer not verified, both cipher lists");

        var actual = OpenSslTrustText.Lines(new TlsTrustEvent
        {
            VerifiesPeer = false,
            CipherSelection = "ECDHE-ECDSA-AES128-GCM-SHA256",
            Tls13CipherSelection = "TLS_AES_128_GCM_SHA256",
        }).ToArray();

        Report(diagnostics, expected, actual);
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void Lines_CipherSelectionWithVerifiedPeer_PrecedesTheTrustAnchors()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        string[] expected = ["Cipher selection: AES128-SHA", "SSL Trust Anchors:", "  CAfile: /ca.pem"];
        diagnostics.Arrange("trust", "VerifiesPeer, file /ca.pem, --ciphers AES128-SHA");

        var actual = OpenSslTrustText.Lines(new TlsTrustEvent { VerifiesPeer = true, CaCertificateFile = "/ca.pem", CipherSelection = "AES128-SHA" }).ToArray();

        Report(diagnostics, expected, actual);
        CollectionAssert.AreEqual(expected, actual);
    }

    // STD-449 (BL-6710): curl 8.23.0 names --crlfile right after the CAfile line, with one space less.
    [TestMethod]
    public void Lines_RevocationListFile_FollowsTheTrustAnchors()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        string[] expected = ["SSL Trust Anchors:", "  CAfile: ca.pem", " CRLfile: rev.crl.pem"];
        diagnostics.Arrange("trust", "VerifiesPeer, file ca.pem, --crlfile rev.crl.pem");

        var actual = OpenSslTrustText.Lines(new TlsTrustEvent { VerifiesPeer = true, CaCertificateFile = "ca.pem", CertificateRevocationListFile = "rev.crl.pem" }).ToArray();

        Report(diagnostics, expected, actual);
        CollectionAssert.AreEqual(expected, actual);
    }

    // STD-451 (BL-6710): a --cacert file that does not load is named nowhere; its failure text follows the heading.
    [TestMethod]
    public void Lines_TrustAnchorsThatFailedToLoad_NameNoSource()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        string[] expected = ["SSL Trust Anchors:"];
        diagnostics.Arrange("trust", "VerifiesPeer, file leaf.key that failed to load");

        var actual = OpenSslTrustText.Lines(new TlsTrustEvent { VerifiesPeer = true, CaCertificateFile = "leaf.key", CertificateRevocationListFile = "x.crl", TrustAnchorsFailedToLoad = true }).ToArray();

        Report(diagnostics, expected, actual);
        CollectionAssert.AreEqual(expected, actual);
    }

    private static void Report(TestDiagnostics diagnostics, string[] expected, string[] actual)
    {
        var expectedText = string.Join("\n", expected);
        var actualText = string.Join("\n", actual);
        diagnostics.Act("lines", actualText);
        diagnostics.Diff("lines", expectedText, actualText);
    }
}
