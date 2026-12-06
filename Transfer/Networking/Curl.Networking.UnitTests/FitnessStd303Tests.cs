using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Tls;

using X509CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// STD-303 (BL-6435): below a non-self-signed <c>--cacert</c> or <c>--proxy-cacert</c> anchor, the
/// Schannel build lets a good stapled OCSP answer settle the server's own certificate, so a leaf with no
/// OCSP address and no CRL distribution point is accepted. The staple answers for the leaf alone: an
/// intermediate below the anchor with no answer still fails "the revocation status is unknown", and a
/// revoked staple still fails "has been revoked" (measured with <c>C:\Windows\System32\curl.exe</c>
/// 8.23.0 against <c>openssl s_server -status_file</c>, direct and through <c>-x https://</c>).
/// </summary>
[TestClass]
public sealed class FitnessStd303Tests
{
    private const string Host = "localhost";

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "curl-std303-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Judge_GoodStapleForALeafUnderTheAnchorWithNoRevocationAddress_AcceptsTheCertificate(bool isProxy)
    {
        using var pki = new Pki(deeper: false);

        var (observed, failure) = Judge(pki, pki.Staple(OcspStapleStatus.Good), isProxy);

        Assert.IsNull(failure);
        Assert.IsTrue(observed.Verified);
    }

    [TestMethod]
    public void Judge_DelegatedGoodStapleForALeafUnderTheAnchor_AcceptsTheCertificate()
    {
        using var pki = new Pki(deeper: false);

        var (_, failure) = Judge(pki, pki.DelegatedGoodStaple());

        Assert.IsNull(failure);
    }

    [TestMethod]
    public void Judge_NoStapleForALeafUnderTheAnchorWithNoRevocationAddress_IsTheRevocationStatusIsUnknown()
    {
        using var pki = new Pki(deeper: false);

        var (_, failure) = Judge(pki, staple: null);

        Assert.AreEqual((CurlExitCode.PeerFailedVerification, TlsFailureMessages.SchannelRevocationStatusUnknown), failure);
    }

    [TestMethod]
    public void Judge_RevokedStapleForALeafUnderTheAnchor_IsHasBeenRevoked()
    {
        using var pki = new Pki(deeper: false);

        var (_, failure) = Judge(pki, pki.Staple(OcspStapleStatus.Revoked));

        Assert.AreEqual((CurlExitCode.PeerFailedVerification, TlsFailureMessages.SchannelChainRevoked), failure);
    }

    [TestMethod]
    public void Judge_GoodStapleWithAnIntermediateBelowTheAnchorWithNoRevocationAddress_IsTheRevocationStatusIsUnknown()
    {
        using var pki = new Pki(deeper: true);

        var (_, failure) = Judge(pki, pki.Staple(OcspStapleStatus.Good));

        Assert.AreEqual((CurlExitCode.PeerFailedVerification, TlsFailureMessages.SchannelRevocationStatusUnknown), failure);
    }

    [TestMethod]
    public void Judge_TheSameChainJudgedWithoutThenWithAGoodStaple_AnswersEachByItsOwnStaple()
    {
        using var pki = new Pki(deeper: false);
        var verification = Verification(pki);
        using var chain = BuildChain(verification, pki);

        var (_, unstapled) = Judge(verification, chain, pki, staple: null);
        var (_, stapled) = Judge(verification, chain, pki, pki.Staple(OcspStapleStatus.Good));
        var (_, unstapledAgain) = Judge(verification, chain, pki, staple: null);

        Assert.AreEqual(TlsFailureMessages.SchannelRevocationStatusUnknown, unstapled?.Message);
        Assert.IsNull(stapled);
        Assert.AreEqual(TlsFailureMessages.SchannelRevocationStatusUnknown, unstapledAgain?.Message);
    }

    private (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) Judge(Pki pki, byte[]? staple, bool isProxy = false)
    {
        var verification = Verification(pki);
        verification = isProxy ? verification.ForProxy() : verification;
        using var chain = BuildChain(verification, pki);
        return Judge(verification, chain, pki, staple);
    }

    private static (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) Judge(
        ServerCertificateVerification verification, X509Chain chain, Pki pki, byte[]? staple) =>
        verification.Judge(SslPolicyErrors.RemoteCertificateChainErrors, chain, Host, [], null, [.. pki.Sent.Select(der => new ReadOnlyMemory<byte>(der))], staple);

    // The engine's statuses under a non-self-signed anchor: no root found, every revocation status unknown.
    // Nothing below the anchor names an OCSP responder or a list, so nothing may be fetched.
    private ServerCertificateVerification Verification(Pki pki)
    {
        var caFile = Path.Combine(_directory, "intOC3.pem");
        File.WriteAllText(caFile, pki.Anchor.ExportCertificatePem());
        X509ChainStatus[] partial = [new() { Status = X509ChainStatusFlags.PartialChain | X509ChainStatusFlags.RevocationStatusUnknown }];
        X509ChainStatus[] unknown = [new() { Status = X509ChainStatusFlags.RevocationStatusUnknown }];
        return new ServerCertificateVerification(new TlsClientOptions(CaCertificateFile: caFile), true, TimeProvider.System)
        {
            FetchOcspResponse = (uri, _) => throw new AssertFailedException($"nothing names an OCSP responder, yet {uri} was asked"),
            FetchRevocationList = (uri, _) => throw new AssertFailedException($"nothing names a list, yet {uri} was fetched"),
            ReadChainStatus = _ => partial,
            ReadCertificatesBelowAnchorStatus = _ => unknown,
        };
    }

    private static X509Chain BuildChain(ServerCertificateVerification verification, Pki pki)
    {
        var (chainPolicy, _, _) = verification.ReadTrustAnchors();
        chainPolicy!.RevocationMode = X509RevocationMode.NoCheck;
        foreach (var der in pki.Sent.Skip(1))
        {
            chainPolicy.ExtraStore.Add(X509CertificateLoader.LoadCertificate(der));
        }

        var chain = new X509Chain { ChainPolicy = chainPolicy };
        chain.Build(pki.Leaf);
        return chain;
    }

    // root -> intOC3 (the --cacert file) -> [int2 ->] leaf, none of them naming an OCSP responder or a
    // CRL distribution point; the leaf's issuer signs its staples.
    private sealed class Pki : IDisposable
    {
        private readonly X509Certificate2 _root;

        private readonly X509Certificate2? _below;

        private readonly ECDsa _anchorKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        private readonly ECDsa _belowKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        public Pki(bool deeper)
        {
            var now = DateTimeOffset.UtcNow;
            using var rootKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            _root = Authority("CN=std303 root", rootKey).CreateSelfSigned(now.AddDays(-3), now.AddDays(30));
            using (var anchor = Authority("CN=std303 intOC3", _anchorKey).Create(_root, now.AddDays(-2), now.AddDays(20), [2]))
            {
                Anchor = anchor.CopyWithPrivateKey(_anchorKey);
            }

            if (deeper)
            {
                using var below = Authority("CN=std303 int2", _belowKey).Create(Anchor, now.AddDays(-2), now.AddDays(15), [4]);
                _below = below.CopyWithPrivateKey(_belowKey);
            }

            using var leafKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var request = new X509CertificateRequest("CN=localhost", leafKey, HashAlgorithmName.SHA256);
            var names = new SubjectAlternativeNameBuilder();
            names.AddDnsName(Host);
            request.CertificateExtensions.Add(names.Build());
            Leaf = request.Create(Issuer, now.AddDays(-1), now.AddDays(10), [3]);
        }

        public X509Certificate2 Anchor { get; }

        public X509Certificate2 Leaf { get; }

        // What the server sends: its own certificate, then every certificate up to and including the anchor.
        public byte[][] Sent => _below is null ? [Leaf.RawData, Anchor.RawData] : [Leaf.RawData, _below.RawData, Anchor.RawData];

        private X509Certificate2 Issuer => _below ?? Anchor;

        private ECDsa IssuerKey => _below is null ? _anchorKey : _belowKey;

        public byte[] Staple(OcspStapleStatus status) => Response(status).Build();

        // "good", signed by a responder the issuer made for OCSP signing, which the response carries.
        public byte[] DelegatedGoodStaple()
        {
            var now = DateTimeOffset.UtcNow;
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var request = new X509CertificateRequest("CN=std303 responder", key, HashAlgorithmName.SHA256);
            request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid(OcspTestPki.OcspSigningOid)], false));
            using var responder = request.Create(Issuer.SubjectName, X509SignatureGenerator.CreateForECDsa(IssuerKey), now.AddDays(-1), now.AddDays(10), [5]);
            return (Response(OcspStapleStatus.Good) with
            {
                Signer = OcspResponseBuilder.EcdsaSigner(key),
                ResponderName = responder.SubjectName.RawData,
                Certificates = [responder.RawData],
            }).Build();
        }

        public void Dispose()
        {
            _root.Dispose();
            Anchor.Dispose();
            _below?.Dispose();
            Leaf.Dispose();
            _anchorKey.Dispose();
            _belowKey.Dispose();
        }

        private OcspResponseBuilder Response(OcspStapleStatus status) => new(Leaf.RawData, Issuer.RawData, DateTimeOffset.UtcNow)
        {
            CertStatus = status,
            Signer = OcspResponseBuilder.EcdsaSigner(IssuerKey),
            ResponderName = Issuer.SubjectName.RawData,
        };

        private static X509CertificateRequest Authority(string subject, ECDsa key)
        {
            var request = new X509CertificateRequest(subject, key, HashAlgorithmName.SHA256);
            request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
            request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
            return request;
        }
    }
}
