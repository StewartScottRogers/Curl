using System.Formats.Asn1;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins that the Schannel build reports an untrusted root before any name constraint: a chain no
/// <c>--cacert</c> certificate anchors is refused as based on an untrusted root even when a CA in it
/// carries a constraint the server certificate breaks (STD-254).
/// </summary>
[TestClass]
public sealed class CertificateNameConstraintsUntrustedRootTests
{
    private const string UntrustedRoot = "schannel: the certificate or certificate chain is based on an untrusted root";

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "curl-untrusted-root-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)] // The Schannel messages are Windows' own; the OpenSSL platforms' order is unchanged.
    public void VerifyPeer_UnanchoredChainBreakingAnExcludedName_IsTheUntrustedRootError()
    {
        var failure = Verify(anchorIsTheUnrelatedRoot: true);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, failure?.ExitCode);
        Assert.AreEqual(UntrustedRoot, failure?.Message);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void VerifyPeer_ChainAnchoredAtTheConstrainedRootBreakingAnExcludedName_IsSchannelError0x8000()
    {
        var failure = Verify(anchorIsTheUnrelatedRoot: false);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, failure?.ExitCode);
        Assert.AreEqual("schannel: error 0x00008000", failure?.Message);
    }

    // rootNC (excluded DNS localhost) -> intUnderNC -> leaf localhost, the server sending all three;
    // the --cacert file lists either an unrelated root or rootNC.
    private (CurlExitCode ExitCode, string Message)? Verify(bool anchorIsTheUnrelatedRoot)
    {
        using var constrainedRoot = CreateAuthority("CN=rootNC", null, ExcludedDns("localhost"));
        using var intermediate = CreateAuthority("CN=intUnderNC", constrainedRoot, null);
        using var unrelatedRoot = CreateAuthority("CN=R1 Root", null, null);
        using var leaf = CreateLeaf(intermediate);
        var caFile = Path.Combine(_directory, "anchor.pem");
        File.WriteAllText(caFile, (anchorIsTheUnrelatedRoot ? unrelatedRoot : constrainedRoot).ExportCertificatePem());
        var verification = new ServerCertificateVerification(
            new TlsClientOptions(CaCertificateFile: caFile, SkipRevocationCheck: true), matchesSchannelBuild: true, TimeProvider.System)
        {
            ReadChainStatus = _ => [new() { Status = anchorIsTheUnrelatedRoot ? X509ChainStatusFlags.UntrustedRoot : X509ChainStatusFlags.PartialChain }],
            ReadCertificatesBelowAnchorStatus = _ => [],
        };
        var (chainPolicy, _, _) = verification.ReadTrustAnchors();
        chainPolicy!.RevocationMode = X509RevocationMode.NoCheck;
        chainPolicy.ExtraStore.Add(constrainedRoot);
        chainPolicy.ExtraStore.Add(intermediate);
        using var chain = new X509Chain { ChainPolicy = chainPolicy };
        CertificateChainBuild.Build(chain, leaf);
        return verification.VerifyPeer(SslPolicyErrors.RemoteCertificateChainErrors, chain, "localhost", []);
    }

    private static byte[] ExcludedDns(string name)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 1, true)))
            {
                using (writer.PushSequence())
                {
                    writer.WriteCharacterString(UniversalTagNumber.IA5String, name, new Asn1Tag(TagClass.ContextSpecific, 2));
                }
            }
        }

        return writer.Encode();
    }

    private static X509Certificate2 CreateAuthority(string subject, X509Certificate2? issuer, byte[]? nameConstraints)
    {
        var key = RSA.Create(2048);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        if (nameConstraints is not null)
        {
            request.CertificateExtensions.Add(new X509Extension(new Oid("2.5.29.30"), nameConstraints, true));
        }

        if (issuer is null)
        {
            return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(30));
        }

        request.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(issuer, true, false));
        using var unkeyed = request.Create(issuer, new DateTimeOffset(issuer.NotBefore), new DateTimeOffset(issuer.NotAfter), RandomNumberGenerator.GetBytes(8));
        return unkeyed.CopyWithPrivateKey(key);
    }

    private static X509Certificate2 CreateLeaf(X509Certificate2 issuer)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        request.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(issuer, true, false));
        return request.Create(issuer, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(10), RandomNumberGenerator.GetBytes(8));
    }
}
