using System.Security.Cryptography;
using System.Text;

namespace Curl.Cryptography;

/// <summary>
/// Pins <see cref="HmacByHashName" /> against RFC 2202 (MD5, SHA-1), RFC 4231 (SHA-2) and NIST's HMAC-SHA3-224 example, and SHA-512/224,
/// SHA-512/256, the rest of SHA-3 and every key longer than a block against <c>openssl mac</c> of OpenSSL 3.5.9.
/// </summary>
[TestClass]
public sealed class HmacByHashNameTests
{
    // NIST's "Sample message for keylen<blocklen", whose key counts up from 00 to 1b.
    private const string SampleMessage = "Sample message for keylen<blocklen";

    // Test case 2 of RFC 2202 and of RFC 4231: the key "Jefe".
    [TestMethod]
    [DataRow("MD5", "750C783E6AB0B503EAA86E310A5DB738")]
    [DataRow("SHA1", "EFFCDF6AE5EB2FA2D27416D5F184DF9C259A7C79")]
    [DataRow("SHA224", "A30E01098BC6DBBF45690F3A7E9E6D0F8BBEA2A39E6148008FD05E44")]
    [DataRow("SHA256", "5BDCC146BF60754E6A042426089575C75A003F089D2739839DEC58B964EC3843")]
    [DataRow("SHA384", "AF45D2E376484031617F78D2B58A6B1B9C7EF464F5A01B47E42EC3736322445E8E2240CA5E69E2C78B3239ECFAB21649")]
    [DataRow("SHA512", "164B7A7BFCF819E2E395FBE73B56E0A387BD64222E831FD610270CD7EA2505549758BF75C05A994A6D034F65F8F0E6FDCAEAB1A34D4A6B4B636E070A38BCE737")]
    public void HashData_OfAPublishedVector_GivesItsMac(string hash, string expected) =>
        Assert.AreEqual(expected, Mac(hash, "Jefe"u8, "what do ya want for nothing?"));

    [TestMethod]
    [DataRow("SHA512/224", "FB4EBD56303FDAEA9F3E32ED474CEB44C867FB9C80ADAF9552490523")]
    [DataRow("SHA512/256", "05EEF178C1285226971503DF0ECC2DFB20416666BAF83CBCCA8043AFCD01BC07")]
    [DataRow("SHA3-224", "332CFD59347FDB8E576E77260BE4ABA2D6DC53117B3BFB52C6D18C04")]
    [DataRow("SHA3-256", "186B8EE333BD586F944B192934E20D5A7FC8DE45BCDDE7DB392F55C98FDBF2B9")]
    [DataRow("SHA3-384", "0774DB636974FB40B9E1730965379E41DE323412CC65723B4261C9C8F8E5D1A55B4C00E0235A9AD7115E52210572C209")]
    [DataRow("SHA3-512", "F8716384EC3666A01EBC21EA9EEA837D0DA162E2DF4BF1FBB66DADC6BE938B95A8C6B1E08445AFF3A477A60CFECC474D67A4BF9C793E5AE38F9D5A17E625B9FA")]
    public void HashData_WithAHashRfc4231Lacks_GivesTheMacOfItsVector(string hash, string expected) =>
        Assert.AreEqual(expected, Mac(hash, CountingKey(28), SampleMessage));

    [TestMethod]
    [DataRow("MD5", "12C8945856D932B34BBE0AF0C6C602BA")]
    [DataRow("SHA224", "B545ECBE345133D75C31460452C5E5709A27EB89171DC72B4B11510D")]
    [DataRow("SHA512/224", "596C5E91E01A2642D87A2EC60E954A531269262941B6C296D4F96BF6")]
    [DataRow("SHA512/256", "57E402645878EC34E0A66C0B0482FDBECF52B7BE491D5C88B0436CEF25E51D38")]
    [DataRow("SHA3-224", "658EB48F305CD66FD81442E15796CE852994A2A2A84DC03928376989")]
    [DataRow("SHA3-256", "1090E1EA1F4D25ECE8D19F0149348B304ED8F75F38CAF52CF8B4653A7704F230")]
    [DataRow("SHA3-384", "AE86007B7BBF0C8DB57C80D260955A15F1F34B67C5271549CE6D14712B84B361781BDBEED4325B70E1D8F27845CCD149")]
    [DataRow("SHA3-512", "C5A6A0399FEA60358B0CDD4C3B849E85DDE3AA5A2CD0C99BA0002507A0828DDBCE38C9E170B3CF16D472D4C692BCB5F9357C2DF87C47A52552287D0EC9A02304")]
    public void HashData_UnderAKeyLongerThanABlock_GivesTheMacOpenSslGives(string hash, string expected) =>
        Assert.AreEqual(expected, Mac(hash, CountingKey(200), SampleMessage));

    [TestMethod]
    public void HashData_WithAnUnknownHashOrNone_IsRefused()
    {
        Assert.ThrowsExactly<ArgumentException>(() => HmacByHashName.HashData(new("SHA0"), [1], [2], new byte[20]));
        Assert.ThrowsExactly<ArgumentException>(() => HmacByHashName.HashSize(default));
    }

    [TestMethod]
    public void HashData_ToADestinationOfAnotherLength_IsRefused() =>
        Assert.ThrowsExactly<ArgumentException>(() => HmacByHashName.HashData(HashAlgorithmName.SHA256, [1], [2], new byte[31]));

    private static string Mac(string hash, ReadOnlySpan<byte> key, string message)
    {
        var mac = new byte[HmacByHashName.HashSize(new(hash))];
        HmacByHashName.HashData(new(hash), key, Encoding.ASCII.GetBytes(message), mac);
        return Convert.ToHexString(mac);
    }

    private static byte[] CountingKey(int length) => [.. Enumerable.Range(0, length).Select(value => (byte)value)];
}
