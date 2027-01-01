using System.Net.Security;
using System.Numerics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// STD-551 (BL-7040, ADR-1997): which of a chain's faults the OpenSSL build refuses it for, as curl 8.24.0 on OpenSSL 3.5.10
/// refused each of these chains sent by a loopback <c>openssl s_server</c>: a <c>--cacert</c> intermediate that is out of date
/// is refused, a <c>--crlfile</c> without the issuer's list goes before the dates and the host name, and with any
/// <c>--crlfile</c> a listed intermediate is no trust anchor.
/// </summary>
[TestClass]
public sealed class FitnessStd551Tests
{
    private const string Host = "localhost";

    private const string OtherHost = "other.test";

    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private string _directory = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void CreateDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "Curl.Networking.UnitTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [DataRow(-30, -2, 10L, "certificate has expired")]
    [DataRow(2, 30, 9L, "certificate is not yet valid")]
    public void Judge_ListedIntermediateOutOfDate_IsRefusedForItsDates(int notBeforeDays, int notAfterDays, long expectedResult, string expectedReason)
    {
        using var root = Authority("CN=STD551 Root", null, -60, 60);
        using var intermediate = Authority("CN=STD551 Intermediate", root, notBeforeDays, notAfterDays);
        using var leaf = Leaf(intermediate, -1, 1);

        var (observed, failure) = Judge([intermediate], [leaf, intermediate], SslPolicyErrors.RemoteCertificateChainErrors);

        Assert.AreEqual(expectedResult, observed.VerifyResult);
        Assert.AreEqual((CurlExitCode.PeerFailedVerification, "SSL certificate problem: " + expectedReason), failure);
    }

    [TestMethod]
    public void Judge_ListedIntermediateInDate_IsAccepted()
    {
        using var root = Authority("CN=STD551 Root", null, -60, 60);
        using var intermediate = Authority("CN=STD551 Intermediate", root, -30, 30);
        using var leaf = Leaf(intermediate, -1, 1);

        var (_, failure) = Judge([intermediate], [leaf, intermediate], SslPolicyErrors.RemoteCertificateChainErrors);

        Assert.IsNull(failure);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Judge_ListedIntermediateExcludingTheHostName_IsRefused(bool matchesSchannelBuild)
    {
        // A NameConstraints extension that excludes the DNS name localhost.
        var excludesHost = new X509Extension("2.5.29.30", Convert.FromHexString("300FA10D300B8209" + "6C6F63616C686F7374"), critical: true);
        using var root = Authority("CN=STD551 Root", null, -60, 60);
        using var intermediate = Authority("CN=STD551 Intermediate", root, -30, 30, excludesHost);
        using var leaf = Leaf(intermediate, -1, 1);

        var (_, failure) = Judge([intermediate], [leaf, intermediate], SslPolicyErrors.RemoteCertificateChainErrors, matchesSchannelBuild: matchesSchannelBuild);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, failure?.ExitCode);
    }

    // .NET on Linux flags no date of the listed certificate a chain ends at, which this chain, built while it was in date, shows everywhere.
    [TestMethod]
    public void Judge_ListedIntermediateExpiredThoughTheChainFlagsNoDate_IsRefused()
    {
        using var root = Authority("CN=STD551 Root", null, -60, 60);
        using var intermediate = Authority("CN=STD551 Intermediate", root, -30, -2);
        using var leaf = Leaf(intermediate, -20, 1);

        var (observed, failure) = Judge([intermediate], [leaf, intermediate], SslPolicyErrors.RemoteCertificateChainErrors, builtDaysAgo: 10);

        Assert.AreEqual(10L, observed.VerifyResult);
        Assert.AreEqual((CurlExitCode.PeerFailedVerification, "SSL certificate problem: certificate has expired"), failure);
    }

    // A --capath certificate beside the system store is an anchor too, and its dates count as a --cacert one's do.
    [TestMethod]
    public void Judge_CaPathIntermediateExpired_IsRefused()
    {
        using var root = Authority("CN=STD551 Root", null, -60, 60);
        using var intermediate = Authority("CN=STD551 Intermediate", root, -30, -2);
        using var leaf = Leaf(intermediate, -1, 1);

        var (_, failure) = Judge([], [leaf, intermediate], SslPolicyErrors.RemoteCertificateChainErrors, caPath: [intermediate]);

        Assert.AreEqual((CurlExitCode.PeerFailedVerification, "SSL certificate problem: certificate has expired"), failure);
    }

    [TestMethod]
    public void Judge_ExpiredCertificateUnderAListedIntermediate_IsRefusedForItsDatesAndNotAsUntrusted()
    {
        using var root = Authority("CN=STD551 Root", null, -60, 60);
        using var intermediate = Authority("CN=STD551 Intermediate", root, -30, 30);
        using var leaf = Leaf(intermediate, -20, -2);

        var (observed, failure) = Judge([intermediate], [leaf, intermediate], SslPolicyErrors.RemoteCertificateChainErrors);

        Assert.AreEqual(10L, observed.VerifyResult);
        Assert.AreEqual((CurlExitCode.PeerFailedVerification, "SSL certificate problem: certificate has expired"), failure);
    }

    [TestMethod]
    [DataRow(false, 3L, "unable to get certificate CRL", DisplayName = "no list of the issuer's: the list is missed first")]
    [DataRow(true, 10L, "certificate has expired", DisplayName = "the issuer's list accepts it: the dates refuse it")]
    public void Judge_ExpiredCertificateWithRevocationLists_IsRefusedForTheMissingListFirst(bool listIsTheIssuers, long expectedResult, string expectedReason)
    {
        using var root = Authority("CN=STD551 Root", null, -60, 60);
        using var other = Authority("CN=STD551 Other Root", null, -60, 60);
        using var leaf = Leaf(root, -20, -2);

        var (observed, failure) = Judge([root], [leaf], SslPolicyErrors.RemoteCertificateChainErrors, listIssuer: listIsTheIssuers ? root : other);

        Assert.AreEqual(expectedResult, observed.VerifyResult);
        Assert.AreEqual((CurlExitCode.PeerFailedVerification, "SSL certificate problem: " + expectedReason), failure);
    }

    [TestMethod]
    public void Judge_CertificateForAnotherHostWithoutTheIssuersList_IsRefusedForTheMissingList()
    {
        using var root = Authority("CN=STD551 Root", null, -60, 60);
        using var other = Authority("CN=STD551 Other Root", null, -60, 60);
        using var leaf = Leaf(root, -1, 1);

        var (observed, failure) = Judge([root], [leaf], SslPolicyErrors.RemoteCertificateNameMismatch, listIssuer: other, host: OtherHost);

        Assert.AreEqual(3L, observed.VerifyResult);
        Assert.AreEqual((CurlExitCode.PeerFailedVerification, "SSL certificate problem: unable to get certificate CRL"), failure);
    }

    [TestMethod]
    public void Judge_ExpiredCertificateUnderAListedIntermediateWithRevocationLists_MissesTheIntermediatesIssuer()
    {
        using var root = Authority("CN=STD551 Root", null, -60, 60);
        using var intermediate = Authority("CN=STD551 Intermediate", root, -30, 30);
        using var leaf = Leaf(intermediate, -20, -2);

        var (observed, failure) = Judge([intermediate], [leaf, intermediate], SslPolicyErrors.RemoteCertificateChainErrors, listIssuer: intermediate);

        Assert.AreEqual(2L, observed.VerifyResult);
        Assert.AreEqual((CurlExitCode.PeerFailedVerification, "SSL certificate problem: unable to get issuer certificate"), failure);
    }

    // Building the chain, and its purpose, come before the lists in OpenSSL.
    [TestMethod]
    [DataRow(false, "self-signed certificate in certificate chain")]
    [DataRow(true, "unsuitable certificate purpose")]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)] // The purpose is the platform chain engine's, pinned on the Windows and Linux ones.
    public void Judge_UntrustedOrUnsuitableCertificateWithoutTheIssuersList_KeepsItsOwnReason(bool isTrusted, string expectedReason)
    {
        using var root = Authority("CN=STD551 Root", null, -60, 60);
        using var other = Authority("CN=STD551 Other Root", null, -60, 60);
        using var leaf = Leaf(root, -1, 1, forClientsOnly: true);

        var (_, failure) = Judge([isTrusted ? root : other], [leaf, root], SslPolicyErrors.RemoteCertificateChainErrors, listIssuer: other);

        Assert.AreEqual((CurlExitCode.PeerFailedVerification, "SSL certificate problem: " + expectedReason), failure);
    }

    // The intermediate joins the trust store only after the build, so the chain is short of it on every platform, as macOS
    // builds it when the intermediate has expired (BL-7693).
    [TestMethod]
    [DataRow(-30, -2, 10L)]
    [DataRow(2, 30, 9L)]
    [DataRow(-30, 30, 20L)]
    public void Of_ChainShortOfAListedIntermediate_JudgesTheIntermediatesDates(int notBeforeDays, int notAfterDays, long expectedResult)
    {
        using var root = Authority("CN=STD551 Omitted Root", null, -60, 60);
        using var intermediate = Authority("CN=STD551 Omitted Intermediate", root, notBeforeDays, notAfterDays);
        using var leaf = Leaf(intermediate, -1, 1);
        using var chain = ChainShortOfItsIssuers(leaf);
        chain.ChainPolicy.CustomTrustStore.Add(intermediate);

        var observed = OpenSslVerifyResult.Of(SslPolicyErrors.RemoteCertificateChainErrors, chain, Now);

        TestDiagnostics.For(TestContext).Assert("verify result", expectedResult, observed);
        Assert.AreEqual(expectedResult, observed);
    }

    [TestMethod]
    public void OmittedOutOfDateIssuers_IssuersThatEndAtNoListedCertificate_AreNone()
    {
        using var root = Authority("CN=STD551 Unlisted Root", null, -60, 60);
        using var intermediate = Authority("CN=STD551 Unlisted Intermediate", root, -30, -2);
        using var leaf = Leaf(intermediate, -1, 1);
        using var chain = ChainShortOfItsIssuers(leaf);
        chain.ChainPolicy.ExtraStore.Add(intermediate);

        var omitted = OpenSslVerifyResult.OmittedOutOfDateIssuers(chain);

        TestDiagnostics.For(TestContext).Assert("omitted", 0, omitted.Length);
        Assert.IsEmpty(omitted);
    }

    [TestMethod]
    public void OmittedOutOfDateIssuers_ChainThatWasNeverBuilt_AreNone()
    {
        using var chain = new X509Chain();

        var omitted = OpenSslVerifyResult.OmittedOutOfDateIssuers(chain);

        TestDiagnostics.For(TestContext).Assert("omitted", 0, omitted.Length);
        Assert.IsEmpty(omitted);
    }

    // A chain built with neither store holding an issuer, as it stands before one is added.
    private static X509Chain ChainShortOfItsIssuers(X509Certificate2 leaf)
    {
        var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.DisableCertificateDownloads = true;
        chain.ChainPolicy.VerificationTime = Now.LocalDateTime;
        chain.Build(leaf);
        return chain;
    }

    private (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) Judge(
        X509Certificate2[] listed,
        X509Certificate2[] sent,
        SslPolicyErrors errors,
        X509Certificate2[]? caPath = null,
        X509Certificate2? listIssuer = null,
        string host = Host,
        bool matchesSchannelBuild = false,
        int builtDaysAgo = 0)
    {
        var options = new TlsClientOptions(CaCertificateFile: listed.Length == 0 ? null : "listed.pem");
        var verification = new ServerCertificateVerification(options, matchesSchannelBuild, TimeProvider.System);
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.DisableCertificateDownloads = true;
        chain.ChainPolicy.ApplicationPolicy.Add(new Oid("1.3.6.1.5.5.7.3.1"));
        chain.ChainPolicy.CustomTrustStore.AddRange(listed);
        chain.ChainPolicy.ExtraStore.AddRange(sent[1..]);
        chain.ChainPolicy.VerificationTime = Now.AddDays(-builtDaysAgo).LocalDateTime;
        chain.Build(sent[0]);
        chain.ChainPolicy.VerificationTime = Now.LocalDateTime;
        TestDiagnostics.For(TestContext).Act(
            "chain",
            string.Join("; ", chain.ChainElements.Select(element => element.Certificate.Subject + " " + string.Join('+', element.ChainElementStatus.Select(status => status.Status)))));
        return verification.Judge(
            errors,
            chain,
            host,
            [.. caPath ?? []],
            listIssuer is null ? null : ListOf(listIssuer),
            [.. sent.Select(certificate => new ReadOnlyMemory<byte>(certificate.RawData))]);
    }

    private CertificateRevocationListFile ListOf(X509Certificate2 issuer)
    {
        var file = Path.Combine(_directory, "list.crl");
        var list = new CertificateRevocationListBuilder().Build(issuer, BigInteger.One, Now.AddDays(1), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1, Now.AddHours(-1));
        File.WriteAllText(file, TestRevocationList.Pem(list));
        return CertificateRevocationListFile.Load(file);
    }

    private static X509Certificate2 Authority(string subject, X509Certificate2? issuer, int notBeforeDays, int notAfterDays, X509Extension? nameConstraints = null)
    {
        var key = RSA.Create(2048);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        if (nameConstraints is not null)
        {
            request.CertificateExtensions.Add(nameConstraints);
        }

        if (issuer is null)
        {
            return request.CreateSelfSigned(Now.AddDays(notBeforeDays), Now.AddDays(notAfterDays));
        }

        using var issued = request.Create(issuer, Now.AddDays(notBeforeDays), Now.AddDays(notAfterDays), RandomNumberGenerator.GetBytes(8));
        return issued.CopyWithPrivateKey(key);
    }

    private static X509Certificate2 Leaf(X509Certificate2 issuer, int notBeforeDays, int notAfterDays, bool forClientsOnly = false)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(Host);
        request.CertificateExtensions.Add(names.Build());
        if (forClientsOnly)
        {
            request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.2")], false));
        }

        // Dates before the issuer's are not taken by Create, so a signature generator issues it.
        var generator = X509SignatureGenerator.CreateForRSA(issuer.GetRSAPrivateKey()!, RSASignaturePadding.Pkcs1);
        return request.Create(issuer.SubjectName, generator, Now.AddDays(notBeforeDays), Now.AddDays(notAfterDays), RandomNumberGenerator.GetBytes(8));
    }
}
