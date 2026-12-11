using Curl.Extension.Abstractions;
using Curl.Extension.OAuth2.Options;

namespace Curl.Extension.OAuth2;

/// <summary>
/// Pins EXT-201 (ADR-1613): the loopback-only exception for a client secret over plain <c>http</c> (ADR-1563) holds only
/// when the connection really stays on loopback, so a <c>--connect-to</c> mapping or <c>--resolve</c> entry that sends the
/// loopback endpoint to an address that is not loopback is refused before any request.
/// </summary>
[TestClass]
public sealed class FitnessExt201Tests
{
    private const string TokenUrl = "http://127.0.0.9:27098/token";

    [TestMethod]
    [DataRow("127.0.0.9:27098:192.0.2.7:27030")]
    [DataRow(":27098:192.0.2.7:")]
    [DataRow("127.0.0.9::localhost:27030")]
    [DataRow("127.0.0.9:27098:[2001:db8::1]:27030")]
    [DataRow("127.0.0.9:27098:[::1")]
    public void Read_SecretOverHttpToLoopbackMappedOffLoopbackByConnectTo_Throws(string connectTo)
    {
        var exception = Assert.ThrowsExactly<OAuth2OptionException>(() => ReadClientCredentials(new([], [connectTo])));

        Assert.AreEqual($"--oauth2-client-credentials needs an https URL when a client secret is sent, not \"{TokenUrl}\".", exception.Message);
    }

    [TestMethod]
    [DataRow("127.0.0.9:27098:192.0.2.7")]
    [DataRow("127.0.0.9:27098:127.0.0.1,192.0.2.7")]
    public void Read_SecretOverHttpToLoopbackPinnedOffLoopbackByResolve_Throws(string resolve)
    {
        Assert.ThrowsExactly<OAuth2OptionException>(() => ReadClientCredentials(new([resolve], [])));
    }

    [TestMethod]
    public void Read_SecretOverHttpMappedToAHostThatResolveSendsOffLoopback_Throws()
    {
        Assert.ThrowsExactly<OAuth2OptionException>(() => ReadClientCredentials(
            new(["relay.test:27030:192.0.2.7"], ["127.0.0.9:27098:relay.test:27030"])));
    }

    [TestMethod]
    public void Read_DeviceEndpointMappedOffLoopback_ThrowsNamingTheDeviceUrlOption()
    {
        var values = new ExtensionOptionValues(
            new Dictionary<string, string>
            {
                ["oauth2-device"] = "https://server.example.com/token",
                ["oauth2-device-url"] = "http://127.0.0.1:27099/device",
                ["oauth2-client-id"] = "offhost",
                ["oauth2-client-secret"] = "OFFHOSTSECRET",
            },
            connectionOverrides: new([], ["127.0.0.1:27099:192.0.2.7:27030"]));

        var exception = Assert.ThrowsExactly<OAuth2OptionException>(() => OAuth2Configuration.Read(values, null));

        StringAssert.StartsWith(exception.Message, "--oauth2-device-url needs an https URL");
    }

    [TestMethod]
    [DataRow(new string[0], new string[0])]
    [DataRow(new string[0], new[] { "127.0.0.9:27098:127.0.0.1:27030" })]
    [DataRow(new string[0], new[] { "127.0.0.9:27098:[::1]:27030" })]
    [DataRow(new string[0], new[] { "other.test:443:192.0.2.7:443" })]
    [DataRow(new[] { "127.0.0.9:27098:127.0.0.1,::1" }, new string[0])]
    [DataRow(new[] { "127.0.0.9:443:192.0.2.7" }, new string[0])]
    public void Read_SecretOverHttpThatStaysOnLoopback_IsAccepted(string[] resolve, string[] connectTo)
    {
        var configuration = ReadClientCredentials(new(resolve, connectTo));

        Assert.AreEqual(new Uri(TokenUrl), configuration?.Request.TokenEndpoint);
    }

    [TestMethod]
    public void Read_SecretOverHttpToIpv6LoopbackMappedToIpv6Loopback_IsAccepted()
    {
        var values = new ExtensionOptionValues(
            new Dictionary<string, string>
            {
                ["oauth2-client-credentials"] = "http://[::1]:27098/token",
                ["oauth2-client-id"] = "offhost",
                ["oauth2-client-secret"] = "OFFHOSTSECRET",
            },
            connectionOverrides: new([], ["[::1]:27098:[::1]:27030"]));

        Assert.IsNotNull(OAuth2Configuration.Read(values, null));
    }

    private static OAuth2Configuration? ReadClientCredentials(ExtensionConnectionOverrides overrides) =>
        OAuth2Configuration.Read(
            new ExtensionOptionValues(
                new Dictionary<string, string>
                {
                    ["oauth2-client-credentials"] = TokenUrl,
                    ["oauth2-client-id"] = "offhost",
                    ["oauth2-client-secret"] = "OFFHOSTSECRET",
                },
                connectionOverrides: overrides),
            null);
}
