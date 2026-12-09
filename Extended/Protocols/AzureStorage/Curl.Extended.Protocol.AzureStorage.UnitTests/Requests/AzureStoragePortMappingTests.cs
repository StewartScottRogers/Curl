namespace Curl.Extended.Protocol.AzureStorage.Requests;

/// <summary>Pins how the URL's port reaches the endpoint and the <c>Host</c> header (BL-5342).</summary>
[TestClass]
public sealed class AzureStoragePortMappingTests
{
    [TestMethod]
    [DataRow("az://127.0.0.1:10000/c/x", 10000)]
    [DataRow("abfs://fs@acct.dfs.core.windows.net:8443/x", 8443)]
    [DataRow("az://acct/c/x", 443)]
    [DataRow("abfs://fs@acct/x", 80)]
    [DataRow("abfss://fs@acct/x", 443)]
    public void Map_UrlPort_IsKeptOrDefaultsToTheSchemesPort(string url, int port) =>
        Assert.AreEqual(port, AzureStorageUrlMapping.Map(new Uri(url)).Port);

    [TestMethod]
    [DataRow(443, "h.example")]
    [DataRow(10000, "h.example:10000")]
    [DataRow(80, "h.example:80")]
    public void HostHeader_Port_IsNamedOnlyWhenNotDefault(int port, string expected) =>
        Assert.AreEqual(expected, new AzureStorageEndpoint("h.example", "/", string.Empty, port).HostHeader);

    [TestMethod]
    public void HostHeader_PlainEndpoint_NamesPort443ButNotPort80() =>
        Assert.AreEqual(
            ("h.example:443", "h.example"),
            (new AzureStorageEndpoint("h.example", "/", string.Empty, 443, UseTls: false).HostHeader, new AzureStorageEndpoint("h.example", "/", string.Empty, 80, UseTls: false).HostHeader));

    [TestMethod]
    [DataRow("az://acct/c/x", true)]
    [DataRow("abfs://fs@acct/x", false)]
    [DataRow("abfss://fs@acct/x", true)]
    public void Map_Scheme_ChoosesTlsAsHadoopAbfsDoes(string url, bool useTls) =>
        Assert.AreEqual(useTls, AzureStorageUrlMapping.Map(new Uri(url)).UseTls);
}
