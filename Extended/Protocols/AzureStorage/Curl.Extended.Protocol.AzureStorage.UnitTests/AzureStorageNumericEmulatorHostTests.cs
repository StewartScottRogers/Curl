using Curl.Extended.Protocol.AzureStorage.Requests;

namespace Curl.Extended.Protocol.AzureStorage;

/// <summary>Pins that a numeric spelling of an emulator's IPv4 address maps to its dotted quad, which resolves (ADR-1490).</summary>
[TestClass]
public sealed class AzureStorageNumericEmulatorHostTests
{
    [TestMethod]
    [DataRow("abfss://fs@0x7f000001/x", "127.0.0.1")]
    [DataRow("abfs://fs@2130706433/x", "127.0.0.1")]
    [DataRow("abfs://fs@127.1/x", "127.0.0.1")]
    [DataRow("abfs://fs@0177.0.0.1/x", "127.0.0.1")]
    [DataRow("abfs://fs@127.0x0.0.1/x", "127.0.0.1")]
    [DataRow("abfs://fs@0x7f.1/x", "127.0.0.1")]
    [DataRow("abfs://fs@10.0x102/x", "10.0.1.2")]
    public void Map_AbfsWithNumericIpv4Spelling_AddressesTheDottedQuadPathStyle(string url, string expectedHost)
    {
        var endpoint = AzureStorageUrlMapping.Map(new Uri(url));

        Assert.AreEqual(expectedHost, endpoint.Host);
        Assert.AreEqual("/fs/x", endpoint.Path);
    }

    [TestMethod]
    [DataRow("az://0x7f000001:27015/devstoreaccount1/ctr/b")]
    [DataRow("az://127.1:27015/devstoreaccount1/ctr/b")]
    [DataRow("az://2130706433:27015/devstoreaccount1/ctr/b")]
    public void Map_AzWithNumericIpv4Spelling_AddressesTheDottedQuadWithTheAccountInThePath(string url)
    {
        var endpoint = AzureStorageUrlMapping.Map(new Uri(url));

        Assert.AreEqual(new AzureStorageEndpoint("127.0.0.1", "/devstoreaccount1/ctr/b", string.Empty, 27015, true), endpoint);
    }
}
