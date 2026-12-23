using System.Text;

namespace Curl.Extension.Sigstore.UnitTests;

[TestClass]
public sealed class SigstoreTrustedRootTests
{
    private const string MediaType = "\"mediaType\":\"application/vnd.dev.sigstore.trustedroot+json;version=0.1\"";

    [TestMethod]
    public void Parse_ATrustedRoot_ReadsItsAuthoritiesLogsAndPeriods()
    {
        using SigstoreFixture fulcio = new();
        using TimestampAuthorityFixture authority = new();
        var json = $$"""
            {
              {{MediaType}},
              "tlogs": [ { "baseUrl": "http://log.example/2026/", "publicKey": { "rawBytes": "AQI=" }, "logId": { "keyId": "Aw==" } }, { "baseUrl": "log.example", "publicKey": { "rawBytes": "AQI=" }, "logId": { "keyId": "Aw==" } }, { "publicKey": { "rawBytes": "AQI=" }, "logId": { "keyId": "Aw==" } } ],
              "certificateAuthorities": [ { "certChain": { "certificates": [ { "rawBytes": "{{Convert.ToBase64String(fulcio.Root.RawData)}}" } ] }, "validFor": { "start": "2021-03-07T03:20:29.000Z", "end": "2022-12-31T23:59:59.999Z" } } ],
              "timestampAuthorities": [ { "certChain": { "certificates": [ { "rawBytes": "{{Convert.ToBase64String(authority.Certificate.RawData)}}" } ] }, "validFor": { "start": "2023-04-14T00:00:00Z" } } ]
            }
            """;

        var trusted = SigstoreTrustedRoot.Parse(Encoding.UTF8.GetBytes(json))!;

        CollectionAssert.AreEqual(new[] { "log.example/2026", "log.example", "" }, trusted.TransparencyLogs.Select(each => each.Name).ToArray());
        var log = trusted.TransparencyLogs[0];
        CollectionAssert.AreEqual(new byte[] { 3 }, log.LogId);
        CollectionAssert.AreEqual(new byte[] { 1, 2 }, log.PublicKey);
        Assert.AreEqual(ValidityPeriod.Always, log.ValidFor);
        Assert.AreEqual(fulcio.Root, trusted.CertificateAuthorities.Single().Certificates.Single());
        Assert.AreEqual(new ValidityPeriod(new(2021, 3, 7, 3, 20, 29, TimeSpan.Zero), new(2022, 12, 31, 23, 59, 59, 999, TimeSpan.Zero)), trusted.CertificateAuthorities.Single().ValidFor);
        Assert.AreEqual(authority.Certificate, trusted.TimestampAuthorities.Single().Certificates.Single());
        Assert.AreEqual(new ValidityPeriod(new(2023, 4, 14, 0, 0, 0, TimeSpan.Zero), DateTimeOffset.MaxValue), trusted.TimestampAuthorities.Single().ValidFor);
    }

    [TestMethod]
    [DataRow("not json")]
    [DataRow("{}")]
    [DataRow("[]")]
    [DataRow("{\"mediaType\":null}")]
    [DataRow("{\"mediaType\":\"application/json\"}")]
    [DataRow("{" + MediaType + ",\"tlogs\":[{\"publicKey\":{\"rawBytes\":\"AQI=\"}}]}", DisplayName = "a log without an ID")]
    [DataRow("{" + MediaType + ",\"tlogs\":[{\"publicKey\":{\"rawBytes\":\"!!\"},\"logId\":{\"keyId\":\"Aw==\"}}]}", DisplayName = "a key that is not base64")]
    [DataRow("{" + MediaType + ",\"tlogs\":[{\"publicKey\":{\"rawBytes\":\"AQI=\",\"validFor\":{\"end\":\"2022-12-31T23:59:59Z\"}},\"logId\":{\"keyId\":\"Aw==\"}}]}", DisplayName = "a period without a start")]
    [DataRow("{" + MediaType + ",\"certificateAuthorities\":[{\"certChain\":{\"certificates\":[{\"rawBytes\":\"AQI=\"}]}}]}", DisplayName = "a certificate that is not one")]
    public void Parse_NotATrustedRoot_GivesNone(string json)
    {
        Assert.IsNull(SigstoreTrustedRoot.Parse(Encoding.UTF8.GetBytes(json)));
    }
}
