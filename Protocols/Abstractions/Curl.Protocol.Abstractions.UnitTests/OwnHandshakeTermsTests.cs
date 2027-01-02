namespace Curl.Protocol.Abstractions;

/// <summary>Pins <see cref="OwnHandshakeTerms" />, and that a provider that does not give them refuses the handshake (ADR-2054).</summary>
[TestClass]
public sealed class OwnHandshakeTermsTests
{
    [TestMethod]
    [DataRow(false, DisplayName = "TLS 1.2")]
    [DataRow(true, DisplayName = "QUIC")]
    public void TermsOfOwnHandshake_NotOverridden_RefuseWithExit35(bool isQuic)
    {
        ITlsProvider provider = new PlainTlsProvider();
        using OwnHandshakeTerms terms = isQuic ? provider.TermsOfOwnQuicHandshake() : provider.TermsOfOwnTls12Handshake([0xC02B]);

        Assert.IsTrue(terms.IsRefused);
        Assert.AreEqual(CurlExitCode.SslConnectError, terms.ExitCode);
        Assert.IsFalse(string.IsNullOrEmpty(terms.ErrorMessage));
        Assert.IsEmpty(terms.CipherSuites);
        Assert.IsNull(terms.ClientCertificateFor([]));
    }

    [TestMethod]
    public void Allowed_WithoutCertificates_HoldsTheSuitesAndDisposesNothing()
    {
        ushort[] suites = [0xC02B, 0xC02F];

        using OwnHandshakeTerms terms = OwnHandshakeTerms.Allowed(suites, _ => null);

        Assert.IsFalse(terms.IsRefused);
        Assert.AreEqual(CurlExitCode.Ok, terms.ExitCode);
        Assert.IsNull(terms.ErrorMessage);
        Assert.AreSame(suites, terms.CipherSuites);
    }

    [TestMethod]
    public void Dispose_WithCertificates_DisposesThemAndGivesNoneAfterwards()
    {
        MemoryStream certificates = new();
        OwnHandshakeTerms terms = OwnHandshakeTerms.Allowed([], _ => throw new AssertFailedException("asked for a disposed certificate"), certificates);

        terms.Dispose();

        Assert.IsFalse(certificates.CanRead);
        Assert.IsNull(terms.ClientCertificateFor([]));
    }

    [TestMethod]
    public void Refused_WithExitCodeOk_Throws() =>
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => OwnHandshakeTerms.Refused(CurlExitCode.Ok, "none"));

    private sealed class PlainTlsProvider : ITlsProvider
    {
        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
            throw new NotSupportedException("never authenticates");
    }
}
