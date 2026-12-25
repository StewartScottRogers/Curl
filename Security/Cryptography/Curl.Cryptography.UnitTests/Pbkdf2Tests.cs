using System.Security.Cryptography;

namespace Curl.Cryptography;

/// <summary>
/// Pins <see cref="Pbkdf2" /> against RFC 6070 (SHA-1) and RFC 7914 section 11 (SHA-256), and the hashes it derives with by hand
/// against <c>openssl kdf</c> of OpenSSL 3.5.9.
/// </summary>
[TestClass]
public sealed class Pbkdf2Tests
{
    [TestMethod]
    [DataRow("SHA1", "password", "salt", 2, "EA6C014DC72D6F8CCD1ED92ACE1D41F0D8DE8957")]
    [DataRow("SHA1", "password", "salt", 4096, "4B007901B765489ABEAD49D926F721D065A429C1")]
    [DataRow("SHA256", "passwd", "salt", 1, "55AC046E56E3089FEC1691C22544B605F94185216DDE0465E68B9D57C20DACBC49CA9CCCF179B645991664B39D77EF317C71B845B1E30BD509112041D3A19783")]
    public void DeriveKey_OfAPublishedVector_GivesItsKey(string hash, string password, string salt, int iterations, string expected) =>
        AssertDerived(hash, password, salt, iterations, expected);

    // Eighty bytes: more than one block of every hash, and no whole number of them.
    [TestMethod]
    [DataRow("MD5", "F6ACD4BDA3E4D3D831A5F61DA9CA9D5C3877566E979F4928778D81BE4F2E9433A31043BBF3945C3551C04A7D834F3956D17470B24AA408C429C63CF53ADA863186526E2E12BBE61BE2B3C4635B87CC8A")]
    [DataRow("SHA224", "947CF079CFC7F2016DCD7EC418840443EDAABB90C496F98CABEEC4BFB1A5A4AAFF68CCA92CF05A6D725502F8E0A8873B2660B7887A9BFD1478837B93C299D848D914A9C92B894081B9545A8198362AE8")]
    [DataRow("SHA512/224", "635AED8AAA4449EA97F7119B559DE27AB73A3F614D617A62E700EA72E3F18C9B4F4021C9644456246E9ED0953EA09BC16FE59840AC4C7F485CC4FCCF7B5AF2DE481D8A0B1F0314E9B925AAA38E3E5E78")]
    [DataRow("SHA512/256", "9FA42EA03F8F8AC08BE344DEF79D9C031E8F773F20A1061F5F38B37F01D32943DDC662E95A95DD1EE33D0EF16CD3659B2C56894EDF8EFF95E7190AA14F1B527334FAF695E70CCD0EE359C8B18FDAEACF")]
    [DataRow("SHA3-224", "78F53C723000C6648B2685CEB66277B3BBC3830063B32AC0983A42F1C289F0975BC974581BAEA9FE612300ABE1EF25988EB3144D536C99D2B303DFFBD56DA6337042DE3BCDC60F5CB037355E85E209E5")]
    [DataRow("SHA3-256", "6677065466C97FDEF1C15AE8D95020CA948334F53ECEEAFC6115DDF405F6D6A4F75BA13A75082D8D8FCB40B84521EA7A5DE36E6BE040E41888894F7EE7ABED7E918EA792FE8D5BF717B47F63E5142D4F")]
    [DataRow("SHA3-384", "3C7EFE23B2A10F89837270324712C2E0BD8559D6C8ED070268239A2C2ABB777B9ADC611D71D2B5336EC5101128C285A38933B94D3FA28093C8117116FA7EEA2B901D189DB89D3ECD540D8800960F7800")]
    [DataRow("SHA3-512", "CF022071B51477A7783157CBF39FE43377494E295DA4D9BB8905117D0A4E998C6C930D02E1291E83DEE21FFC71163FED3DC6FCE250FD476214815E7CCDACCF86F91FE5D8CEBEEB6D589100B4943C6FC6")]
    public void DeriveKey_WithAHashTheBaseClassLibraryLacks_GivesTheKeyOpenSslGives(string hash, string expected) =>
        AssertDerived(hash, "password", "salt", 3, expected);

    [TestMethod]
    [DataRow("SHA256")]
    [DataRow("SHA224")]
    public void DeriveKey_WithoutAnIteration_IsRefused(string hash) =>
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Pbkdf2.DeriveKey(new(hash), [1], [2], 0, new byte[20]));

    [TestMethod]
    public void DeriveKey_WithAnUnknownHash_IsRefused() =>
        Assert.ThrowsExactly<ArgumentException>(() => Pbkdf2.DeriveKey(new HashAlgorithmName("SHA0"), [1], [2], 1, new byte[20]));

    private static void AssertDerived(string hash, string password, string salt, int iterations, string expected)
    {
        var key = new byte[expected.Length / 2];

        Pbkdf2.DeriveKey(new(hash), System.Text.Encoding.ASCII.GetBytes(password), System.Text.Encoding.ASCII.GetBytes(salt), iterations, key);

        Assert.AreEqual(expected, Convert.ToHexString(key));
    }
}
