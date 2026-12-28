using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// BL-7455: each <c>--ciphers</c> alias selects the suites, in the order, that curl 8.24.0 on OpenSSL 3.5.10 sends in its
/// ClientHello for <c>--tls-max 1.2 --ciphers ALIAS:@SECLEVEL=0</c>, measured against <c>openssl s_server</c>.
/// </summary>
[TestClass]
public sealed class OpenSslCipherStringMeasuredAliasTests
{
    [TestMethod]
    [DataRow("ALL", "c02c c030 00a3 009f cca9 cca8 ccaa c0ad c09f c05d c061 c057 c053 00a7 c02b c02f 00a2 009e c0ac c09e c05c c060 c056 c052 00a6 c0af c0ae c0a3 c0a2 c024 c028 006b 006a c073 c077 00c4 00c3 006d 00c5 c023 c027 0067 0040 c072 c076 00be 00bd 006c 00bf c00a c014 0039 0038 0088 0087 c019 003a 0089 c009 c013 0033 0032 0045 0044 c018 0034 0046 009d c09d c051 009c c09c c050 c0a1 c0a0 003d 00c0 003c 00ba 0035 0084 002f 0041")]
    [DataRow("COMPLEMENTOFALL", "c006 c010 c015 003b 0002 0001")]
    [DataRow("COMPLEMENTOFDEFAULT", "00a3 c0ad c09f c05d c061 c057 c053 00a7 00a2 c0ac c09e c05c c060 c056 c052 00a6 c0af c0ae c0a3 c0a2 006a c073 c077 00c4 00c3 006d 00c5 0040 c072 c076 00be 00bd 006c 00bf 0038 0088 0087 c019 003a 0089 0032 0045 0044 c018 0034 0046 c09d c051 c09c c050 c0a1 c0a0 00c0 00ba 0084 0041")]
    [DataRow("DEFAULT", "c02c c030 009f cca9 cca8 ccaa c02b c02f 009e c024 c028 006b c023 c027 0067 c00a c014 0039 c009 c013 0033 009d 009c 003d 003c 0035 002f")]
    [DataRow("HIGH", "c02c c030 00a3 009f cca9 cca8 ccaa c0ad c09f c05d c061 c057 c053 00a7 c02b c02f 00a2 009e c0ac c09e c05c c060 c056 c052 00a6 c024 c028 006b 006a c073 c077 00c4 00c3 006d 00c5 c023 c027 0067 0040 c072 c076 00be 00bd 006c 00bf c00a c014 0039 0038 0088 0087 c019 003a 0089 c009 c013 0033 0032 0045 0044 c018 0034 0046 009d c09d c051 009c c09c c050 003d 00c0 003c 00ba 0035 0084 002f 0041")]
    [DataRow("MEDIUM", "c0af c0ae c0a3 c0a2 c0a1 c0a0")]
    [DataRow("eNULL", "c006 c010 c015 003b 0002 0001")]
    [DataRow("NULL", "c006 c010 c015 003b 0002 0001")]
    [DataRow("aNULL", "00a7 00a6 006d 00c5 006c 00bf c019 003a 0089 c018 0034 0046 c015")]
    [DataRow("kRSA", "009d c09d c051 009c c09c c050 c0a1 c0a0 003d 00c0 003c 00ba 003b 0035 0084 002f 0041 0002 0001")]
    [DataRow("RSA", "009d c09d c051 009c c09c c050 c0a1 c0a0 003d 00c0 003c 00ba 003b 0035 0084 002f 0041 0002 0001")]
    [DataRow("aRSA", "c030 009f cca8 ccaa c09f c061 c053 c02f 009e c09e c060 c052 c0a3 c0a2 c028 006b c077 00c4 c027 0067 c076 00be c014 0039 0088 c013 0033 0045 c010 009d c09d c051 009c c09c c050 c0a1 c0a0 003d 00c0 003c 00ba 003b 0035 0084 002f 0041 0002 0001")]
    [DataRow("aDSS", "00a3 c057 00a2 c056 006a 00c3 0040 00bd 0038 0087 0032 0044")]
    [DataRow("DSS", "00a3 c057 00a2 c056 006a 00c3 0040 00bd 0038 0087 0032 0044")]
    [DataRow("aECDSA", "c02c cca9 c0ad c05d c02b c0ac c05c c0af c0ae c024 c073 c023 c072 c00a c009 c006")]
    [DataRow("ECDSA", "c02c cca9 c0ad c05d c02b c0ac c05c c0af c0ae c024 c073 c023 c072 c00a c009 c006")]
    [DataRow("kDHE", "00a3 009f ccaa c09f c057 c053 00a7 00a2 009e c09e c056 c052 00a6 c0a3 c0a2 006b 006a 00c4 00c3 006d 00c5 0067 0040 00be 00bd 006c 00bf 0039 0038 0088 0087 003a 0089 0033 0032 0045 0044 0034 0046")]
    [DataRow("kEDH", "00a3 009f ccaa c09f c057 c053 00a7 00a2 009e c09e c056 c052 00a6 c0a3 c0a2 006b 006a 00c4 00c3 006d 00c5 0067 0040 00be 00bd 006c 00bf 0039 0038 0088 0087 003a 0089 0033 0032 0045 0044 0034 0046")]
    [DataRow("DH", "00a3 009f ccaa c09f c057 c053 00a7 00a2 009e c09e c056 c052 00a6 c0a3 c0a2 006b 006a 00c4 00c3 006d 00c5 0067 0040 00be 00bd 006c 00bf 0039 0038 0088 0087 003a 0089 0033 0032 0045 0044 0034 0046")]
    [DataRow("DHE", "00a3 009f ccaa c09f c057 c053 00a2 009e c09e c056 c052 c0a3 c0a2 006b 006a 00c4 00c3 0067 0040 00be 00bd 0039 0038 0088 0087 0033 0032 0045 0044")]
    [DataRow("EDH", "00a3 009f ccaa c09f c057 c053 00a2 009e c09e c056 c052 c0a3 c0a2 006b 006a 00c4 00c3 0067 0040 00be 00bd 0039 0038 0088 0087 0033 0032 0045 0044")]
    [DataRow("kECDHE", "c02c c030 cca9 cca8 c0ad c05d c061 c02b c02f c0ac c05c c060 c0af c0ae c024 c028 c073 c077 c023 c027 c072 c076 c00a c014 c019 c009 c013 c018 c006 c010 c015")]
    [DataRow("kEECDH", "c02c c030 cca9 cca8 c0ad c05d c061 c02b c02f c0ac c05c c060 c0af c0ae c024 c028 c073 c077 c023 c027 c072 c076 c00a c014 c019 c009 c013 c018 c006 c010 c015")]
    [DataRow("ECDH", "c02c c030 cca9 cca8 c0ad c05d c061 c02b c02f c0ac c05c c060 c0af c0ae c024 c028 c073 c077 c023 c027 c072 c076 c00a c014 c019 c009 c013 c018 c006 c010 c015")]
    [DataRow("ECDHE", "c02c c030 cca9 cca8 c0ad c05d c061 c02b c02f c0ac c05c c060 c0af c0ae c024 c028 c073 c077 c023 c027 c072 c076 c00a c014 c009 c013 c006 c010")]
    [DataRow("EECDH", "c02c c030 cca9 cca8 c0ad c05d c061 c02b c02f c0ac c05c c060 c0af c0ae c024 c028 c073 c077 c023 c027 c072 c076 c00a c014 c009 c013 c006 c010")]
    [DataRow("AECDH", "c019 c018 c015")]
    [DataRow("AES", "c02c c030 00a3 009f c0ad c09f 00a7 c02b c02f 00a2 009e c0ac c09e 00a6 c0af c0ae c0a3 c0a2 c024 c028 006b 006a 006d c023 c027 0067 0040 006c c00a c014 0039 0038 c019 003a c009 c013 0033 0032 c018 0034 009d c09d 009c c09c c0a1 c0a0 003d 003c 0035 002f")]
    [DataRow("AES128", "c02b c02f 00a2 009e c0ac c09e 00a6 c0ae c0a2 c023 c027 0067 0040 006c c009 c013 0033 0032 c018 0034 009c c09c c0a0 003c 002f")]
    [DataRow("AES256", "c02c c030 00a3 009f c0ad c09f 00a7 c0af c0a3 c024 c028 006b 006a 006d c00a c014 0039 0038 c019 003a 009d c09d c0a1 003d 0035")]
    [DataRow("AESGCM", "c02c c030 00a3 009f 00a7 c02b c02f 00a2 009e 00a6 009d 009c")]
    [DataRow("AESCCM", "c0ad c09f c0ac c09e c0af c0ae c0a3 c0a2 c09d c09c c0a1 c0a0")]
    [DataRow("AESCCM8", "c0af c0ae c0a3 c0a2 c0a1 c0a0")]
    [DataRow("CHACHA20", "cca9 cca8 ccaa")]
    [DataRow("ARIA", "c05d c061 c057 c053 c05c c060 c056 c052 c051 c050")]
    [DataRow("ARIA128", "c05c c060 c056 c052 c050")]
    [DataRow("ARIA256", "c05d c061 c057 c053 c051")]
    [DataRow("ARIAGCM", "c05d c061 c057 c053 c05c c060 c056 c052 c051 c050")]
    [DataRow("CAMELLIA", "c073 c077 00c4 00c3 00c5 c072 c076 00be 00bd 00bf 0088 0087 0089 0045 0044 0046 00c0 00ba 0084 0041")]
    [DataRow("CAMELLIA128", "c072 c076 00be 00bd 00bf 0045 0044 0046 00ba 0041")]
    [DataRow("CAMELLIA256", "c073 c077 00c4 00c3 00c5 0088 0087 0089 00c0 0084")]
    [DataRow("CBC", "c024 c028 006b 006a c073 c077 00c4 00c3 006d 00c5 c023 c027 0067 0040 c072 c076 00be 00bd 006c 00bf c00a c014 0039 0038 0088 0087 c019 003a 0089 c009 c013 0033 0032 0045 0044 c018 0034 0046 003d 00c0 003c 00ba 0035 0084 002f 0041")]
    [DataRow("MD5", "0001")]
    [DataRow("SHA1", "c00a c014 0039 0038 0088 0087 c019 003a 0089 c009 c013 0033 0032 0045 0044 c018 0034 0046 c006 c010 c015 0035 0084 002f 0041 0002")]
    [DataRow("SHA", "c00a c014 0039 0038 0088 0087 c019 003a 0089 c009 c013 0033 0032 0045 0044 c018 0034 0046 c006 c010 c015 0035 0084 002f 0041 0002")]
    [DataRow("SHA256", "006b 006a 00c4 00c3 006d 00c5 c023 c027 0067 0040 c072 c076 00be 00bd 006c 00bf 003d 00c0 003c 00ba 003b")]
    [DataRow("SHA384", "c024 c028 c073 c077")]
    [DataRow("SSLv3", "0039 0038 0088 0087 003a 0089 0033 0032 0045 0044 0034 0046 0035 0084 002f 0041 0002 0001")]
    [DataRow("TLSv1", "c00a c014 c019 c009 c013 c018 c006 c010 c015")]
    [DataRow("TLSv1.0", "c00a c014 c019 c009 c013 c018 c006 c010 c015")]
    [DataRow("TLSv1.2", "c02c c030 00a3 009f cca9 cca8 ccaa c0ad c09f c05d c061 c057 c053 00a7 c02b c02f 00a2 009e c0ac c09e c05c c060 c056 c052 00a6 c0af c0ae c0a3 c0a2 c024 c028 006b 006a c073 c077 00c4 00c3 006d 00c5 c023 c027 0067 0040 c072 c076 00be 00bd 006c 00bf 009d c09d c051 009c c09c c050 c0a1 c0a0 003d 00c0 003c 00ba 003b")]
    [DataRow("SUITEB128", "c02b c02c")]
    [DataRow("SUITEB128ONLY", "c02b")]
    [DataRow("SUITEB192", "c02c")]
    [DataRow("ALL:@STRENGTH", "c02c c030 00a3 009f cca9 cca8 ccaa c0ad c09f c05d c061 c057 c053 00a7 c024 c028 006b 006a c073 c077 00c4 00c3 006d 00c5 c00a c014 0039 0038 0088 0087 c019 003a 0089 009d c09d c051 003d 00c0 0035 0084 c02b c02f 00a2 009e c0ac c09e c05c c060 c056 c052 00a6 c023 c027 0067 0040 c072 c076 00be 00bd 006c 00bf c009 c013 0033 0032 0045 0044 c018 0034 0046 009c c09c c050 003c 00ba 002f 0041 c0af c0ae c0a3 c0a2 c0a1 c0a0")]
    public void Expand_AnAlias_SelectsTheSuitesCurlSends(string value, string measured) => Assert.AreEqual(measured, Offerable(value));

    [TestMethod]
    [DataRow("LOW")]
    [DataRow("aDH")]
    [DataRow("3DES")]
    [DataRow("DES")]
    [DataRow("RC4")]
    [DataRow("RC2")]
    [DataRow("IDEA")]
    [DataRow("SEED")]
    [DataRow("kDHr")]
    [DataRow("kDHd")]
    [DataRow("aGOST")]
    [DataRow("kGOST")]
    [DataRow("EXPORT")]
    [DataRow("EXP")]
    public void Expand_AnAliasCurlRefuses_SelectsNothing(string alias) => Assert.AreEqual(0, OpenSslCipherString.Expand(alias)!.Count);

    // curl is exit 35, no ciphers available, for these: a list it takes, of suites it has nothing to run with.
    [TestMethod]
    [DataRow("PSK")]
    [DataRow("kPSK")]
    [DataRow("aPSK")]
    [DataRow("kRSAPSK")]
    [DataRow("kECDHEPSK")]
    [DataRow("kDHEPSK")]
    [DataRow("SRP")]
    [DataRow("kSRP")]
    [DataRow("aSRP")]
    public void Expand_APreSharedKeyAlias_SelectsOnlySuitesNeverOffered(string alias)
    {
        Assert.AreNotEqual(0, OpenSslCipherString.Expand(alias)!.Count);
        Assert.AreEqual(string.Empty, Offerable(alias));
    }

    private static string Offerable(string value) =>
        string.Join(' ', OpenSslCipherString.Expand(value)!.Where(suite => Tls12CipherSuite.Find((ushort)suite) is not null).Select(suite => ((ushort)suite).ToString("x4", System.Globalization.CultureInfo.InvariantCulture)));
}
