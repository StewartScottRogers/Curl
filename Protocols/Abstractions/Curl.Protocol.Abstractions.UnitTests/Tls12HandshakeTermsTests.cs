namespace Curl.Protocol.Abstractions;

/// <summary>Pins <see cref="Tls12HandshakeTerms" />, and that a provider that does not give them refuses the handshake (ADR-2054).</summary>
[TestClass]
public sealed class Tls12HandshakeTermsTests
{
    [TestMethod]
    public void TermsOfOwnTls12Handshake_NotOverridden_RefuseWithExit35()
    {
        using Tls12HandshakeTerms terms = ((ITlsProvider)new PlainTlsProvider()).TermsOfOwnTls12Handshake([0xC02B]);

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

        using Tls12HandshakeTerms terms = Tls12HandshakeTerms.Allowed(suites, _ => null);

        Assert.IsFalse(terms.IsRefused);
        Assert.AreEqual(CurlExitCode.Ok, terms.ExitCode);
        Assert.IsNull(terms.ErrorMessage);
        Assert.AreSame(suites, terms.CipherSuites);
    }

    [TestMethod]
    public void Dispose_WithCertificates_DisposesThem()
    {
        MemoryStream certificates = new();

        Tls12HandshakeTerms.Allowed([], _ => null, certificates).Dispose();

        Assert.IsFalse(certificates.CanRead);
    }

    [TestMethod]
    public void Refused_WithExitCodeOk_Throws() =>
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Tls12HandshakeTerms.Refused(CurlExitCode.Ok, "none"));

    private sealed class PlainTlsProvider : ITlsProvider
    {
        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
            throw new NotSupportedException("never authenticates");
    }
}
