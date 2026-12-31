using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Tls;

using X509CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// STD-341 (BL-6496, ADR-1559): with <c>--cacert</c> the Schannel build takes a good staple signed by an
/// OCSP signing responder the <c>--cacert</c> root issued for the intermediate's leaf, and a good staple from
/// the intermediate overrules a CRL that lists the leaf (measured with <c>C:\Windows\System32\curl.exe</c>
/// 8.23.0 against <c>openssl s_server -status_file</c>: exit 0, direct and through <c>-x https://</c>).
/// A responder that chains to no trusted certificate still leaves the status unknown, and a revoked
/// intermediate is not answered by the leaf's staple.
/// </summary>
[TestClass]
public sealed class FitnessStd341Tests
{
    private const string Host = "localhost";

    private static readonly X509ChainStatus[] Unknown = [new() { Status = X509ChainStatusFlags.RevocationStatusUnknown }];

    private static readonly X509ChainStatus[] Revoked = [new() { Status = X509ChainStatusFlags.Revoked }];

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "curl-std341-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Judge_GoodStapleFromAResponderTheCaCertRootIssued_AcceptsTheCertificate(bool isProxy)
    {
        using var pki = new Pki();
        using var responder = pki.Responder(pki.Root, pki.RootKey);

        var (observed, failure) = Judge(pki, Unknown, pki.StapleSignedBy(responder), isProxy);

        Assert.IsNull(failure);
        Assert.IsTrue(observed.Verified);
    }

    [TestMethod]
    public void Judge_GoodStapleFromAResponderOfAnUntrustedRoot_IsJudgedAsNoStaple()
    {
        using var pki = new Pki();
        using var otherKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var otherRoot = Pki.Authority("CN=STD-341 other root", otherKey).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-10), DateTimeOffset.UtcNow.AddDays(30));
        using var responder = pki.Responder(otherRoot, otherKey);

        var (_, failure) = Judge(pki, Unknown, pki.StapleSignedBy(responder, otherRoot.RawData));

        Assert.IsNotNull(failure);
        Assert.AreEqual(Judge(pki, Unknown, staple: null).Failure, failure);
    }

    [TestMethod]
    public void Judge_RootDelegatedStapleCarryingACertificateThatDoesNotParse_IsJudgedAsNoStaple()
    {
        using var pki = new Pki();
        using var responder = pki.Responder(pki.Root, pki.RootKey);

        var (_, failure) = Judge(pki, Unknown, pki.StapleSignedBy(responder, [0x30, 0x00]));

        Assert.IsNotNull(failure);
        Assert.AreEqual(Judge(pki, Unknown, staple: null).Failure, failure);
    }

    [TestMethod]
    public void Judge_RootDelegatedStapleWithoutAChain_IsJudgedAsNoStaple()
    {
        using var pki = new Pki();
        using var responder = pki.Responder(pki.Root, pki.RootKey);
        var verification = Verification(pki, Unknown);
        ReadOnlyMemory<byte>[] sent = [.. pki.Sent.Select(der => new ReadOnlyMemory<byte>(der))];

        var stapled = verification.Judge(SslPolicyErrors.RemoteCertificateChainErrors, null, Host, [], null, sent, pki.StapleSignedBy(responder));
        var unstapled = verification.Judge(SslPolicyErrors.RemoteCertificateChainErrors, null, Host, [], null, sent, null);

        Assert.IsNotNull(stapled.Failure);
        Assert.AreEqual(unstapled.Failure, stapled.Failure);
    }

    [TestMethod]
    public void Judge_GoodStapleFromTheIssuerForALeafItsListRevokes_AcceptsTheCertificate()
    {
        using var pki = new Pki();

        var (observed, failure) = Judge(pki, Revoked, pki.StapleFromTheIntermediate());

        Assert.IsNull(failure);
        Assert.IsTrue(observed.Verified);
    }

    [TestMethod]
    public void Judge_GoodStapleForAChainErrorThatCarriesNoStatus_IsStillRefused()
    {
        using var pki = new Pki();
        ReadOnlyMemory<byte>[] sent = [.. pki.Sent.Select(der => new ReadOnlyMemory<byte>(der))];
        var staple = pki.StapleFromTheIntermediate();

        // The system store decides here: with --cacert the chain's statuses alone would, whatever the error flags say.
        (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) JudgeWith(X509ChainStatus[] chainStatus) =>
            new ServerCertificateVerification(new TlsClientOptions(), true, TimeProvider.System) { ReadChainStatus = _ => chainStatus }
                .Judge(SslPolicyErrors.RemoteCertificateChainErrors, null, Host, [], null, sent, staple);

        Assert.IsNull(JudgeWith(Revoked).Failure, "the staple must be one that answers a revocation status");
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, JudgeWith([]).Failure?.ExitCode);
    }

    [TestMethod]
    public void Judge_NoStapleForALeafItsListRevokes_IsRefused()
    {
        using var pki = new Pki();

        var (observed, failure) = Judge(pki, Revoked, staple: null);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, failure?.ExitCode);
        Assert.IsFalse(observed.Verified);
    }

    [TestMethod]
    public void Judge_GoodStapleWhileARevokedIntermediateIsBelowTheAnchor_IsJudgedAsNoStaple()
    {
        using var pki = new Pki();
        var verification = Verification(pki, Revoked, intermediatesStatus: Revoked);
        using var chain = BuildChain(verification, pki);

        ReadOnlyMemory<byte>[] sent = [.. pki.Sent.Select(der => new ReadOnlyMemory<byte>(der))];

        var (_, stapled) = verification.Judge(SslPolicyErrors.RemoteCertificateChainErrors, chain, Host, [], null, sent, pki.StapleFromTheIntermediate());
        var (_, unstapled) = verification.Judge(SslPolicyErrors.RemoteCertificateChainErrors, chain, Host, [], null, sent, null);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, stapled?.ExitCode);
        Assert.AreEqual(unstapled, stapled);
    }

    private (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) Judge(Pki pki, X509ChainStatus[] chainStatus, byte[]? staple, bool isProxy = false)
    {
        var verification = Verification(pki, chainStatus);
        verification = isProxy ? verification.ForProxy() : verification;
        using var chain = BuildChain(verification, pki);
        return verification.Judge(
            SslPolicyErrors.RemoteCertificateChainErrors, chain, Host, [], null, [.. pki.Sent.Select(der => new ReadOnlyMemory<byte>(der))], staple);
    }

    // The online check's verdict on the server's own certificate stands in for the engine's statuses;
    // nothing names an OCSP responder or a list, so nothing may be fetched.
    private ServerCertificateVerification Verification(Pki pki, X509ChainStatus[] chainStatus, X509ChainStatus[]? intermediatesStatus = null)
    {
        var caFile = Path.Combine(_directory, "root.pem");
        File.WriteAllText(caFile, pki.Root.ExportCertificatePem());
        return new ServerCertificateVerification(new TlsClientOptions(CaCertificateFile: caFile), true, TimeProvider.System)
        {
            FetchOcspResponse = (uri, _) => throw new AssertFailedException($"nothing names an OCSP responder, yet {uri} was asked"),
            FetchRevocationList = (uri, _) => throw new AssertFailedException($"nothing names a list, yet {uri} was fetched"),
            ReadChainStatus = _ => chainStatus,
            ReadIntermediatesBelowAnchorStatus = _ => intermediatesStatus ?? [],
        };
    }

    private static X509Chain BuildChain(ServerCertificateVerification verification, Pki pki)
    {
        var (chainPolicy, _, _) = verification.ReadTrustAnchors();
        chainPolicy!.RevocationMode = X509RevocationMode.NoCheck;
        chainPolicy.ExtraStore.Add(X509CertificateLoader.LoadCertificate(pki.Intermediate.RawData));
        var chain = new X509Chain { ChainPolicy = chainPolicy };
        chain.Build(pki.Leaf);
        return chain;
    }

    // root (the --cacert file) -> intOK -> leaf; the server sends the leaf and intOK.
    private sealed class Pki : IDisposable
    {
        private readonly ECDsa _intermediateKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        private readonly ECDsa _responderKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        public Pki()
        {
            var now = DateTimeOffset.UtcNow;
            Root = Authority("CN=STD-341 root", RootKey).CreateSelfSigned(now.AddDays(-10), now.AddDays(30));
            Intermediate = Authority("CN=STD-341 intOK", _intermediateKey).Create(Root.SubjectName, X509SignatureGenerator.CreateForECDsa(RootKey), now.AddDays(-9), now.AddDays(20), [2]);
            using var leafKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var request = new X509CertificateRequest("CN=localhost", leafKey, HashAlgorithmName.SHA256);
            var names = new SubjectAlternativeNameBuilder();
            names.AddDnsName(Host);
            request.CertificateExtensions.Add(names.Build());
            Leaf = request.Create(Intermediate.SubjectName, X509SignatureGenerator.CreateForECDsa(_intermediateKey), now.AddDays(-1), now.AddDays(10), [3]);
        }

        public ECDsa RootKey { get; } = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        public X509Certificate2 Root { get; }

        public X509Certificate2 Intermediate { get; }

        public X509Certificate2 Leaf { get; }

        public byte[][] Sent => [Leaf.RawData, Intermediate.RawData];

        // An OCSP signing responder with id-pkix-ocsp-nocheck, as the finding's root-delegated one.
        public X509Certificate2 Responder(X509Certificate2 issuer, ECDsa issuerKey)
        {
            var now = DateTimeOffset.UtcNow;
            var request = new X509CertificateRequest("CN=STD-341 responder", _responderKey, HashAlgorithmName.SHA256);
            request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid(OcspTestPki.OcspSigningOid)], false));
            request.CertificateExtensions.Add(new X509Extension("1.3.6.1.5.5.7.48.1.5", [0x05, 0x00], false));
            return request.Create(issuer.SubjectName, X509SignatureGenerator.CreateForECDsa(issuerKey), now.AddDays(-5), now.AddDays(10), [5]);
        }

        // "good" for the leaf, signed by the responder, which the response carries first, then the certificates given.
        public byte[] StapleSignedBy(X509Certificate2 responder, params byte[][] alsoCarried) => (Response() with
        {
            Signer = OcspResponseBuilder.EcdsaSigner(_responderKey),
            ResponderName = responder.SubjectName.RawData,
            Certificates = [responder.RawData, .. alsoCarried],
        }).Build();

        public byte[] StapleFromTheIntermediate() => Response().Build();

        public void Dispose()
        {
            Root.Dispose();
            Intermediate.Dispose();
            Leaf.Dispose();
            RootKey.Dispose();
            _intermediateKey.Dispose();
            _responderKey.Dispose();
        }

        public static X509CertificateRequest Authority(string subject, ECDsa key)
        {
            var request = new X509CertificateRequest(subject, key, HashAlgorithmName.SHA256);
            request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
            request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
            return request;
        }

        private OcspResponseBuilder Response() => new(Leaf.RawData, Intermediate.RawData, DateTimeOffset.UtcNow)
        {
            Signer = OcspResponseBuilder.EcdsaSigner(_intermediateKey),
            ResponderName = Intermediate.SubjectName.RawData,
        };
    }
}
