using Curl.Testing;

using static Curl.Networking.Pkcs12FileBuilder;

namespace Curl.Networking;

/// <summary>BL-7374: what <see cref="Pkcs12MacCheck" /> leaves to the base class library's own refusal.</summary>
[TestClass]
public sealed class Pkcs12MacCheckTests
{
    private const string Passphrase = "secret";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void Verifies_AHashItDoesNotKnow_IsFalse()
    {
        using var key = System.Security.Cryptography.RSA.Create(2048);
        using var certificate = CertificateFor("1.2.840.113549.1.1.1", key.ExportRSAPublicKey());
        var file = WithMac(Passphrase, Safe(CertificateBag(certificate)));
        ReadOnlySpan<byte> sha1 = [0x06, 0x05, 0x2B, 0x0E, 0x03, 0x02, 0x1A];
        var algorithm = file.AsSpan().LastIndexOf(sha1);

        var before = Pkcs12MacCheck.Verifies(file, Passphrase);
        file[algorithm + sha1.Length - 1] = 0x1B;
        var after = Pkcs12MacCheck.Verifies(file, Passphrase);

        TestDiagnostics.For(TestContext).Assert("verified with SHA-1, then not", "true, false", (before, after));
        Assert.IsTrue(before);
        Assert.IsFalse(after);
    }

    [TestMethod]
    public void Verifies_BytesThatAreNoFile_IsFalse()
    {
        var isVerified = Pkcs12MacCheck.Verifies([1, 2, 3], Passphrase);

        TestDiagnostics.For(TestContext).Assert("verified", false, isVerified);
        Assert.IsFalse(isVerified);
    }
}
