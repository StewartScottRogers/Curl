using System.Security.Cryptography;

using Curl.Testing;

namespace Curl.Cryptography;

/// <summary>
/// The derivation with SHA-2, against <c>openssl kdf -keylen 72 -kdfopt hexpass:006b0000 -kdfopt hexsalt:0807060504030201
/// -kdfopt iter:3 -kdfopt id:3 PKCS12KDF</c> of OpenSSL 3.5.
/// </summary>
[TestClass]
public sealed class Pkcs12KeyDerivationHashTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow("SHA256", "2DD58BFFF367A94B264FC8C4549DFC102C815711FF4A7246AA2920C5CD8B16C4B9B12A838B6ADD5D5966445B80E11F90F27CD78F5189B45E09076C8F33DDE3E1B02B9AA571070CFE")]
    [DataRow("SHA512", "98C0E5F5C710792D2102415989A5A54302553F9680249D6028EF2B805CB3BE7029F8C1819C2CEB0F39E9763ED35A3FB5A70A0F66EC1D6A98CCAEBBBFE093773A163C13BDFF680850")]
    public void Derive_MatchesOpenSsl(string hash, string expected)
    {
        var derived = new byte[72];

        Pkcs12KeyDerivation.Derive(new HashAlgorithmName(hash), "k", [8, 7, 6, 5, 4, 3, 2, 1], 3, Pkcs12KeyDerivation.MacKey, derived);

        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("hash", hash);
        diagnostics.Act("derived", Convert.ToHexString(derived));
        diagnostics.Assert("derived", expected, Convert.ToHexString(derived));
        Assert.AreEqual(expected, Convert.ToHexString(derived));
    }
}
