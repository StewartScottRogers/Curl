namespace Curl.Extension.Abstractions.Certificates;

/// <summary>Pins that a checking TLS provider asked for a target's trust gives curl's provider for it, still checked (ADR-1815).</summary>
[TestClass]
public sealed class CertificateCheckingTlsProviderTrustTests
{
    [TestMethod]
    public void TrustedFor_ChecksTheProviderCurlsGivesForTheTarget()
    {
        TrustSwitchingTlsProvider curls = new("curl's");
        ConnectTarget target = new("idp.example", 443, true) { IgnoresInsecure = true };

        ITlsProvider trusted = new CertificateCheckingTlsProvider(curls, CertificateCheckHooks.None).TrustedFor(target);

        Assert.AreSame(target, curls.Asked);
        Assert.IsInstanceOfType<CertificateCheckingTlsProvider>(trusted);
        Assert.AreEqual("switched", trusted.VerifyServerCertificateChain([], "idp.example").ErrorMessage);
    }

    private sealed class TrustSwitchingTlsProvider(string name) : ITlsProvider
    {
        public ConnectTarget? Asked { get; private set; }

        public ITlsProvider TrustedFor(ConnectTarget target)
        {
            Asked = target;
            return new TrustSwitchingTlsProvider("switched");
        }

        public ServerCertificateChainVerdict VerifyServerCertificateChain(IReadOnlyList<ReadOnlyMemory<byte>> certificates, string targetHost) =>
            ServerCertificateChainVerdict.Rejected(CurlExitCode.PeerFailedVerification, name);

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
            throw new NotSupportedException("never authenticates");
    }
}
