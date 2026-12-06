using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Tls;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// STD-300 (BL-6432): a stapled OCSP response answers only for the server's own certificate,
/// so in the Schannel build a good staple no longer hides an intermediate whose revocation
/// status the online check could not fetch. curl 8.23.0's Schannel build fails that chain
/// <c>curl: (60) schannel: the revocation status is unknown</c>, staple or not, accepts it
/// under <c>--ssl-revoke-best-effort</c>, and accepts a leaf the anchor issued directly with a
/// good staple (measured with <c>C:\Windows\System32\curl.exe</c> 8.23.0 against
/// <c>openssl s_server -status_file</c>).
/// </summary>
[TestClass]
public sealed class FitnessStd300Tests
{
    private const bool SchannelBuild = true;

    private static readonly X509ChainStatus[] UnavailableRevocation =
    [
        new() { Status = X509ChainStatusFlags.RevocationStatusUnknown },
        new() { Status = X509ChainStatusFlags.OfflineRevocation },
    ];

    [TestMethod]
    public void Judge_GoodStapleWithAnIntermediateWhoseRevocationIsUnknown_IsExit60AsWithoutAStaple()
    {
        using var pki = new OcspTestPki();
        var options = new TlsClientOptions(CaCertificateFile: "root.pem");

        var (_, stapled) = Judge(pki, options, intermediatesStatus: UnavailableRevocation);
        var (_, unstapled) = Judge(pki, options, intermediatesStatus: UnavailableRevocation, staple: false);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, stapled?.ExitCode);
        Assert.AreNotEqual(TlsFailureMessages.SchannelChainRevoked, stapled?.Message);
        Assert.AreEqual(unstapled, stapled);
    }

    [TestMethod]
    public void Judge_GoodStapleForALeafTheAnchorIssued_StillAcceptsTheCertificate()
    {
        using var pki = new OcspTestPki();

        var (observed, failure) = Judge(pki, new TlsClientOptions(CaCertificateFile: "root.pem"), intermediatesStatus: []);

        Assert.IsNull(failure);
        Assert.IsFalse(observed.RevocationCheckIncomplete);
    }

    [TestMethod]
    public void Judge_GoodStapleWithNoChainBuilt_AcceptsWhatTheHandshakeFoundNoFaultIn()
    {
        using var pki = new OcspTestPki();
        var verification = new ServerCertificateVerification(new TlsClientOptions(CaCertificateFile: "root.pem"), SchannelBuild, TimeProvider.System)
        {
            ReadIntermediatesBelowAnchorStatus = _ => throw new AssertFailedException("no chain, so no intermediate is read"),
        };

        var (_, failure) = verification.Judge(
            SslPolicyErrors.None, null, "localhost", [], null, [.. pki.Chain.Select(der => new ReadOnlyMemory<byte>(der))], Staple(pki));

        Assert.IsNull(failure);
    }

    [TestMethod]
    public void ReadIntermediatesBelowAnchorStatus_AnExpiredIntermediate_IsRead()
    {
        var now = DateTimeOffset.UtcNow;
        using var chain = BuildThreeLevelChain(now, intermediateExpired: true, leafExpired: false);
        var verification = new ServerCertificateVerification(new TlsClientOptions(CaCertificateFile: "root.pem"), SchannelBuild, TimeProvider.System);

        var statuses = verification.ReadIntermediatesBelowAnchorStatus(chain);

        Assert.IsTrue(statuses.Any(status => status.Status.HasFlag(X509ChainStatusFlags.NotTimeValid)));
    }

    [TestMethod]
    public void ReadIntermediatesBelowAnchorStatus_AnExpiredLeaf_IsNotRead()
    {
        var now = DateTimeOffset.UtcNow;
        using var chain = BuildThreeLevelChain(now, intermediateExpired: false, leafExpired: true);
        var verification = new ServerCertificateVerification(new TlsClientOptions(CaCertificateFile: "root.pem"), SchannelBuild, TimeProvider.System);

        var statuses = verification.ReadIntermediatesBelowAnchorStatus(chain);

        Assert.IsTrue(chain.ChainElements[0].ChainElementStatus.Any(status => status.Status.HasFlag(X509ChainStatusFlags.NotTimeValid)));
        Assert.IsEmpty(statuses);
    }

    private static byte[] Staple(OcspTestPki pki) =>
        (pki.Response(DateTimeOffset.UtcNow) with { CertStatus = OcspStapleStatus.Good }).Build();

    // The whole chain's status is the online check's: revocation unknown or offline; the
    // intermediates' share of it is what the test names. The server sends only its own certificate.
    private static (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) Judge(
        OcspTestPki pki,
        TlsClientOptions options,
        X509ChainStatus[] intermediatesStatus,
        bool staple = true)
    {
        var verification = new ServerCertificateVerification(options, SchannelBuild, TimeProvider.System)
        {
            ReadChainStatus = _ => UnavailableRevocation,
            ReadIntermediatesBelowAnchorStatus = _ => intermediatesStatus,
        };
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.CustomTrustStore.Add(pki.Ca);
        chain.Build(pki.Leaf);
        return verification.Judge(
            SslPolicyErrors.RemoteCertificateChainErrors, chain, "localhost", [], null, [new ReadOnlyMemory<byte>(pki.Leaf.RawData)], staple ? Staple(pki) : null);
    }

    // root -> intermediate -> leaf, the root the only custom trust anchor, built without a revocation check.
    private static X509Chain BuildThreeLevelChain(DateTimeOffset now, bool intermediateExpired, bool leafExpired)
    {
        using var rootKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var intermediateKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var leafKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var rootRequest = new CertificateRequest("CN=std300-root", rootKey, HashAlgorithmName.SHA256);
        rootRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var root = rootRequest.CreateSelfSigned(now.AddDays(-30), now.AddDays(30));
        var intermediateRequest = new CertificateRequest("CN=std300-intermediate", intermediateKey, HashAlgorithmName.SHA256);
        intermediateRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        var intermediateUntil = intermediateExpired ? now.AddDays(-1) : now.AddDays(20);
        using var intermediatePublic = intermediateRequest.Create(root, now.AddDays(-20), intermediateUntil, new byte[] { 1 });
        using var intermediate = intermediatePublic.CopyWithPrivateKey(intermediateKey);
        var leafRequest = new CertificateRequest("CN=localhost", leafKey, HashAlgorithmName.SHA256);
        // A certificate cannot outlive its issuer, so under an expired intermediate the leaf ends with it.
        var leafUntil = intermediateExpired ? intermediateUntil.AddDays(-1) : leafExpired ? now.AddDays(-2) : now.AddDays(10);
        var leaf = leafRequest.Create(intermediate, now.AddDays(-10), leafUntil, new byte[] { 2 });
        var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.CustomTrustStore.Add(X509CertificateLoader.LoadCertificate(root.RawData));
        chain.ChainPolicy.ExtraStore.Add(X509CertificateLoader.LoadCertificate(intermediate.RawData));
        chain.Build(leaf);
        return chain;
    }
}
