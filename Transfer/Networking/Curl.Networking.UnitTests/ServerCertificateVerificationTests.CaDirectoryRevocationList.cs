using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins OpenSSL curl's <c>--crlfile</c> check of a chain anchored by a <c>--capath</c> root the
/// server does not send (STD-219): the lists are checked up to that root, the directory's
/// <c>&lt;hash&gt;.r&lt;n&gt;</c> lists among them (STD-233).
/// </summary>
[TestClass]
public sealed class ServerCertificateVerificationCaDirectoryRevocationListTests
{
    private const string Host = "capath-crl.test";

    private static X509Certificate2 s_root = null!;
    private static X509Certificate2 s_intermediate = null!;
    private static X509Certificate2 s_leaf = null!;

    private string _directory = null!;

    [ClassInitialize]
    public static void CreateCertificates(TestContext context)
    {
        s_root = CreateCa("CN=STD219 Root", null);
        s_intermediate = CreateCa("CN=STD219 Intermediate", s_root);
        s_leaf = CreateLeaf(s_intermediate);
    }

    [ClassCleanup]
    public static void DisposeCertificates()
    {
        s_leaf.Dispose();
        s_intermediate.Dispose();
        s_root.Dispose();
    }

    [TestInitialize]
    public void CreateDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "curl-capath-crl-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    public void VerifyChain_CaDirectoryRootAndEmptyListsFromBothAuthorities_Accepts()
    {
        var verdict = Verify(s_root, EmptyList(s_root), EmptyList(s_intermediate));

        Assert.AreEqual(ServerCertificateChainVerdict.Accepted, verdict);
    }

    [TestMethod]
    public void VerifyChain_CaDirectoryRootAndAListRevokingTheServerCertificate_IsCertificateRevoked()
    {
        var verdict = Verify(s_root, EmptyList(s_root), List(s_intermediate, s_leaf));

        AssertRefused("SSL certificate OpenSSL verify result: certificate revoked (23)", verdict);
    }

    [TestMethod]
    public void VerifyChain_CaDirectoryRootAndNoListFromTheRoot_IsUnableToGetTheList()
    {
        var verdict = Verify(s_root, EmptyList(s_intermediate));

        AssertRefused("SSL certificate OpenSSL verify result: unable to get certificate CRL (3)", verdict);
    }

    [TestMethod]
    public void VerifyChain_CaDirectoryHoldingOnlyTheIntermediate_IsUnableToGetIssuerCertificate()
    {
        var verdict = Verify(s_intermediate, EmptyList(s_root), EmptyList(s_intermediate));

        AssertRefused("SSL certificate OpenSSL verify result: unable to get issuer certificate (2)", verdict);
    }

    [TestMethod]
    public void VerifyChain_HashedRootListRevokingTheIntermediateAndAnOlderEmptyListInTheFile_IsCertificateRevoked()
    {
        WriteHashedList(s_root, 0, List(s_root, s_intermediate));

        var verdict = Verify(s_root, EmptyList(s_root, hoursOld: 2), EmptyList(s_intermediate));

        AssertRefused(Revoked, verdict);
    }

    [TestMethod]
    public void VerifyChain_HashedRootListRevokingTheIntermediateAndNoRootListInTheFile_IsCertificateRevoked()
    {
        WriteHashedList(s_root, 0, List(s_root, s_intermediate));

        var verdict = Verify(s_root, EmptyList(s_intermediate));

        AssertRefused(Revoked, verdict);
    }

    [TestMethod]
    public void VerifyChain_HashedIntermediateListRevokingTheServerCertificate_IsCertificateRevoked()
    {
        WriteHashedList(s_intermediate, 0, List(s_intermediate, s_leaf));

        var verdict = Verify(s_root, EmptyList(s_root));

        AssertRefused(Revoked, verdict);
    }

    [TestMethod]
    public void VerifyChain_NewerEmptyListInTheFileThanTheHashedRevokingList_Accepts()
    {
        WriteHashedList(s_root, 0, List(s_root, s_intermediate, hoursOld: 2));

        var verdict = Verify(s_root, EmptyList(s_root), EmptyList(s_intermediate));

        Assert.AreEqual(ServerCertificateChainVerdict.Accepted, verdict);
    }

    [TestMethod]
    public void VerifyChain_SecondHashedListNewerThanTheFirst_IsCertificateRevoked()
    {
        WriteHashedList(s_root, 0, EmptyList(s_root, hoursOld: 2));
        WriteHashedList(s_root, 1, List(s_root, s_intermediate));

        var verdict = Verify(s_root, EmptyList(s_intermediate));

        AssertRefused(Revoked, verdict);
    }

    [TestMethod]
    [DataRow("no list at all", DisplayName = "no block")]
    [DataRow("-----BEGIN X509 CRL-----\nAAAA\n-----END X509 CRL-----", DisplayName = "undecodable block")]
    public void VerifyChain_HashedListAfterAFileThatDoesNotLoad_IsNotRead(string unloadable)
    {
        WriteHashedList(s_root, 0, unloadable);
        WriteHashedList(s_root, 1, EmptyList(s_root));

        var verdict = Verify(s_root, EmptyList(s_intermediate));

        AssertRefused("SSL certificate OpenSSL verify result: unable to get certificate CRL (3)", verdict);
    }

    [TestMethod]
    public void VerifyChain_RootListOnlyInASecondDirectory_IsRead()
    {
        var second = Path.Combine(_directory, "second");
        Directory.CreateDirectory(second);
        File.WriteAllText(Path.Combine(second, $"{OpenSslSubjectNameHash.Of(s_root.SubjectName)}.r0"), List(s_root, s_intermediate));

        var verdict = VerifyWithSecondDirectory(s_root, second, EmptyList(s_intermediate));

        AssertRefused(Revoked, verdict);
    }

    private const string Revoked = "SSL certificate OpenSSL verify result: certificate revoked (23)";

    private static void AssertRefused(string message, ServerCertificateChainVerdict verdict)
    {
        Assert.AreEqual(message, verdict.ErrorMessage);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, verdict.ExitCode);
    }

    private string CaDirectory => Path.Combine(_directory, "capath");

    private void WriteHashedList(X509Certificate2 issuer, int number, string list)
    {
        Directory.CreateDirectory(CaDirectory);
        File.WriteAllText(Path.Combine(CaDirectory, $"{OpenSslSubjectNameHash.Of(issuer.SubjectName)}.r{number}"), list);
    }

    // The OpenSSL build, as --capath <directory> --crlfile <lists>, for a server sending its
    // certificate and the intermediate.
    private ServerCertificateChainVerdict Verify(X509Certificate2 anchor, params string[] lists) =>
        VerifyWithSecondDirectory(anchor, null, lists);

    private ServerCertificateChainVerdict VerifyWithSecondDirectory(X509Certificate2 anchor, string? secondDirectory, params string[] lists)
    {
        Directory.CreateDirectory(CaDirectory);
        File.WriteAllText(Path.Combine(CaDirectory, $"{OpenSslSubjectNameHash.Of(anchor.SubjectName)}.0"), anchor.ExportCertificatePem());
        var listFile = Path.Combine(_directory, "lists.pem");
        File.WriteAllText(listFile, string.Join('\n', lists));
        var directories = secondDirectory is null ? CaDirectory : $"{CaDirectory}{Path.PathSeparator}{secondDirectory}";
        var options = new TlsClientOptions(CaCertificateDirectory: directories, CertificateRevocationListFile: listFile);
        var verification = new ServerCertificateVerification(options, false, TimeProvider.System);
        return verification.VerifyChain([s_leaf.RawData, s_intermediate.RawData], Host);
    }

    private static string EmptyList(X509Certificate2 issuer, int hoursOld = 1) => List(issuer, null, hoursOld);

    private static string List(X509Certificate2 issuer, X509Certificate2? revoked, int hoursOld = 1)
    {
        var builder = new CertificateRevocationListBuilder();
        if (revoked is not null)
        {
            builder.AddEntry(revoked);
        }

        var now = DateTimeOffset.UtcNow;
        var der = builder.Build(issuer, 1, now.AddDays(1), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1, now.AddHours(-hoursOld));
        return PemEncoding.WriteString("X509 CRL", der);
    }

    private static X509Certificate2 CreateCa(string subject, X509Certificate2? issuer)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        if (issuer is null)
        {
            return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(30));
        }

        request.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(issuer, true, false));
        // The issuer's validity is truncated to whole seconds, so a child ending "now + 30 days" can outlast it.
        using var certificate = request.Create(issuer, DateTimeOffset.UtcNow.AddDays(-2), new DateTimeOffset(issuer.NotAfter.AddDays(-1)), RandomNumberGenerator.GetBytes(8));
        return certificate.CopyWithPrivateKey(key);
    }

    private static X509Certificate2 CreateLeaf(X509Certificate2 issuer)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={Host}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(Host);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(issuer, true, false));
        return request.Create(issuer, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(10), RandomNumberGenerator.GetBytes(8));
    }
}
