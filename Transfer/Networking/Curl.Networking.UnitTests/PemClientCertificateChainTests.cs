using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// BL-7064, each answer measured with curl 8.24.0 on OpenSSL 4.1.1 (ADR-1735): one PEM block of a <c>--cert</c> file that does
/// not load fails the file with OpenSSL's error for that block, wherever in the file it stands.
/// </summary>
[TestClass]
public sealed class PemClientCertificateChainTests
{
    private const string WrongTag = "error:068000A8:asn1 encoding routines::wrong tag";

    private const string BadEndLine = "error:04800066:PEM routines::bad end line";

    private const string HeaderTooLong = "error:0680007B:asn1 encoding routines::header too long";

    private const string TooLong = "error:0680009B:asn1 encoding routines::too long";

    private const string FieldMissing = "error:06800079:asn1 encoding routines::field missing";

    private static string s_first = null!;

    private static string s_second = null!;

    public TestContext TestContext { get; set; } = null!;

    [ClassInitialize]
    public static void CreateCertificates(TestContext context)
    {
        s_first = NewCertificatePem("CN=first");
        s_second = NewCertificatePem("CN=second");
    }

    [TestMethod]
    [DataRow("AAAA", WrongTag)]
    [DataRow("MAMCAQE=", WrongTag, DisplayName = "a SEQUENCE holding an INTEGER")]
    [DataRow("not*base64", "error:04800064:PEM routines::bad base64 decode")]
    [DataRow("", "error:00000000:lib(0)::reason(0)")]
    [DataRow("MIIB", HeaderTooLong)]
    [DataRow("MA==", HeaderTooLong, DisplayName = "a tag alone")]
    [DataRow("MP8=", HeaderTooLong, DisplayName = "a length of 127 octets")]
    [DataRow("MAA=", FieldMissing)]
    [DataRow("MIIBbw==", TooLong, DisplayName = "a certificate cut off after its header")]
    [DataRow("MAQwAwIB", TooLong, DisplayName = "an element longer than its parent")]
    [DataRow("MAMwMAA=", TooLong, DisplayName = "a nested element longer than its parent")]
    [DataRow("MAQwAgAA", "error:0680009F:asn1 encoding routines::unexpected eoc")]
    [DataRow("MAMwggE=", HeaderTooLong, DisplayName = "a nested header cut short")]
    public void Read_ACertificateBlockThatDoesNotLoad_IsOpenSslsErrorWhereverItStands(string contents, string error)
    {
        var malformed = Block("CERTIFICATE", contents);

        AssertFails(error, malformed + s_first);
        AssertFails(error, s_first + malformed);
        AssertFails(error, s_first + s_second + malformed);
        AssertFails(error, s_first + Block("X509 CERTIFICATE", contents));
    }

    [TestMethod]
    public void Read_AnUnfinishedOrMislabelledBlock_IsABadEndLine()
    {
        AssertFails(BadEndLine, s_first + s_second[..^30]);
        AssertFails(BadEndLine, s_first + s_second.Replace("END CERTIFICATE", "END FOO", StringComparison.Ordinal));
    }

    [TestMethod]
    public void Read_ABlankLineInsideACertificate_MakesAHeaderOfWhatIsBeforeIt()
    {
        var lines = s_second.Split('\n');

        AssertFails("error:0480006B:PEM routines::not proc type", s_first + string.Join('\n', [.. lines[..3], "", .. lines[3..]]));
        AssertReads("CN=first CN=second", s_first + string.Join('\n', [lines[0], "", .. lines[1..]]));
    }

    [TestMethod]
    public void Read_ATextWithoutACertificate_HasNoStartLine()
    {
        AssertFails("error:0480006C:PEM routines::no start line", "nothing here\n-----BEGIN -----x\n-----BEGIN----\n");
        AssertFails("error:0480006C:PEM routines::no start line", Block("PRIVATE KEY", "AAAA"));
    }

    [TestMethod]
    public void Read_BlocksOfOtherLabelsAndTextBetween_ArePassedOver() =>
        AssertReads("CN=first CN=second", s_first + "junk\n" + Block("FOO", "AAAA") + Block("TRUSTED CERTIFICATE", "AAAA") + s_second + "trailing junk");

    [TestMethod]
    public void Read_AnEncryptedKeysHeader_IsNotItsContents() =>
        AssertReads("CN=first", Block("RSA PRIVATE KEY", "Proc-Type: 4,ENCRYPTED\nDEK-Info: AES-128-CBC,00\n\nAAAA") + s_first.ReplaceLineEndings("\r\n"));

    [TestMethod]
    public void Read_ATrustedCertificateFirst_IsReadWithoutItsTrustSettings()
    {
        byte[] trusted = [.. Der(s_first), 0x30, 0x00];

        AssertReads("CN=first CN=second", Block("TRUSTED CERTIFICATE", Convert.ToBase64String(trusted)) + s_second);
    }

    [TestMethod]
    public void Read_NestingDeeperThanACertificates_IsAWrongTag()
    {
        byte[] nested = [];
        for (var depth = 0; depth < 40; depth++)
        {
            nested = [0x30, (byte)nested.Length, .. nested];
        }

        AssertFails(WrongTag, Block("CERTIFICATE", Convert.ToBase64String(nested)));
    }

    private void AssertFails(string error, string text)
    {
        var (pem, openSslError) = PemClientCertificateChain.Read(text, 0);

        TestDiagnostics.For(TestContext).Assert("error", error, openSslError);
        Assert.AreEqual(error, openSslError);
        Assert.IsNull(pem);
    }

    private void AssertReads(string subjects, string text)
    {
        var (pem, openSslError) = PemClientCertificateChain.Read(text, 2);

        Assert.IsNull(openSslError, openSslError);
        var certificates = new X509Certificate2Collection();
        certificates.ImportFromPem(pem);
        var read = string.Join(" ", certificates.Select(certificate => certificate.Subject));
        SslStreamTlsProvider.DisposeAll(certificates);
        TestDiagnostics.For(TestContext).Assert("subjects", subjects, read);
        Assert.AreEqual(subjects, read);
    }

    private static string Block(string label, string contents) => $"-----BEGIN {label}-----\n{contents}\n-----END {label}-----\n";

    private static byte[] Der(string pem)
    {
        using var certificate = X509Certificate2.CreateFromPem(pem);
        return certificate.RawData;
    }

    private static string NewCertificatePem(string subject)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var certificate = new CertificateRequest(subject, key, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return certificate.ExportCertificatePem() + "\n";
    }
}
