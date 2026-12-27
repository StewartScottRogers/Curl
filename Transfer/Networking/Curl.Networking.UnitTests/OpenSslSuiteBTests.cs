namespace Curl.Networking;

/// <summary>BL-7460: how a cipher string turns OpenSSL's Suite B mode on.</summary>
[TestClass]
public sealed class OpenSslSuiteBTests
{
    [TestMethod]
    [DataRow("AES128-SHA:SUITEB128", "TLS_RSA_WITH_AES_128_CBC_SHA")]
    [DataRow("SUITEB192:-ALL", "TLS_ECDHE_ECDSA_WITH_AES_256_GCM_SHA384")]
    public void Expand_TurnsSuiteBOnOnlyAtTheStartOfTheValue(string value, string suite) =>
        Assert.AreEqual(suite, string.Join(
\ ', OpenSslCipherString.Expand(value)!));

    [TestMethod]
    public void SecurityLevelIn_ASuiteBValue_SetsNoLevel() => Assert.IsNull(OpenSslCipherString.SecurityLevelIn("SUITEB128:@SECLEVEL=0"));

    [TestMethod]
    public void NamedBy_ALowerCaseName_IsNoMode() => Assert.IsNull(OpenSslSuiteB.NamedBy("suiteb128"));
}
