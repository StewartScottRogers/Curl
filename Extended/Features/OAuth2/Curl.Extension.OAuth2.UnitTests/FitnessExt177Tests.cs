using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.OAuth2.Flows;
using Curl.Extension.OAuth2.Http;
using Curl.Extension.OAuth2.Options;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.OAuth2;

/// <summary>
/// Pins EXT-177 (ADR-1563): with <c>--oauth2-client-secret</c>, a plain <c>http</c> token or device authorization endpoint
/// is refused before any request, since RFC 6749 §2.3.1 and §3.2 require TLS wherever the client password goes; a loopback
/// IP literal is the one exception, and https endpoints still get their request.
/// </summary>
[TestClass]
public sealed class FitnessExt177Tests
{
    [TestMethod]
    public void ActivatedBy_ClientCredentialsWithASecretAndAPlainHttpTokenEndpoint_IsRefusedAsABadValue()
    {
        var error = Assert.ThrowsExactly<ArgumentException>(() => OAuth2Options.ActivatedBy(OAuth2OptionsTests.Given(
            ("oauth2-client-credentials", "http://tokenhost.test:47002/token"), ("oauth2-client-id", "cid"), ("oauth2-client-secret", "CSECRET1"))));

        StringAssert.StartsWith(error.Message, "--oauth2-client-credentials needs an https URL when a client secret is sent, not \"http://tokenhost.test:47002/token\"");
    }

    [TestMethod]
    [DataRow("http://tokenhost.test:47002/token", "https://tokenhost.test/device", "--oauth2-device needs an https URL when a client secret is sent, not \"http://tokenhost.test:47002/token\".")]
    [DataRow("https://tokenhost.test/token", "http://tokenhost.test:47002/device", "--oauth2-device-url needs an https URL when a client secret is sent, not \"http://tokenhost.test:47002/device\".")]
    public void Read_DeviceWithASecretAndAPlainHttpEndpoint_ThrowsNamingThatEndpointsOption(string tokenUrl, string deviceUrl, string expected)
    {
        var exception = Assert.ThrowsExactly<OAuth2OptionException>(() => Read(
            ("oauth2-device", tokenUrl), ("oauth2-device-url", deviceUrl), ("oauth2-client-id", "cid"), ("oauth2-client-secret", "DEVSECRET")));

        Assert.AreEqual(expected, exception.Message);
    }

    [TestMethod]
    [DataRow("http://10.0.0.1/token")]
    [DataRow("http://localhost:47002/token")]
    [DataRow("HTTP://TOKENHOST.TEST/token")]
    public void Read_PkceWithASecretAndAPlainHttpTokenEndpointThatIsNoLoopbackIpLiteral_Throws(string tokenUrl)
    {
        Assert.ThrowsExactly<OAuth2OptionException>(() => Read(
            ("oauth2-pkce", tokenUrl), ("oauth2-authorize-url", "https://server.example.com/authorize"), ("oauth2-client-id", "cid"), ("oauth2-client-secret", "S")));
    }

    [TestMethod]
    [DataRow("http://127.0.0.1:47002/token")]
    [DataRow("http://[::1]:47002/token")]
    [DataRow("https://tokenhost.test/token")]
    public void Read_ClientCredentialsWithASecretAndAnHttpsOrLoopbackIpEndpoint_IsAccepted(string tokenUrl)
    {
        var configuration = Read(("oauth2-client-credentials", tokenUrl), ("oauth2-client-id", "cid"), ("oauth2-client-secret", "CSECRET1"));

        Assert.AreEqual(new Uri(tokenUrl), configuration?.Request.TokenEndpoint);
    }

    [TestMethod]
    public void Read_DeviceWithoutASecretAndPlainHttpEndpoints_IsAccepted()
    {
        var configuration = Read(
            ("oauth2-device", "http://tokenhost.test/token"), ("oauth2-device-url", "http://tokenhost.test/device"), ("oauth2-client-id", "cid"));

        Assert.AreEqual(new Uri("http://tokenhost.test/device"), configuration?.FlowEndpoint);
    }

    [TestMethod]
    public void Read_PkceWithASecretAndAPlainHttpAuthorizeUrl_IsAccepted()
    {
        var configuration = Read(
            ("oauth2-pkce", "https://tokenhost.test/token"), ("oauth2-authorize-url", "http://tokenhost.test/authorize"), ("oauth2-client-id", "cid"), ("oauth2-client-secret", "S"));

        Assert.AreEqual(new Uri("http://tokenhost.test/authorize"), configuration?.FlowEndpoint);
    }

    [TestMethod]
    public async Task ExecuteAsync_ClientCredentialsWithASecretAndAnHttpsTokenEndpoint_StillSendsTheTokenRequest()
    {
        var connection = new RecordedConnection(FlowResponses.Token("ACCESSTOK-1"));
        var connector = new QueuedConnector(connection);
        var hook = OAuth2Options.ActivatedBy(OAuth2OptionsTests.Given(
            ("oauth2-client-credentials", "https://tokenhost.test/token"), ("oauth2-client-id", "cid"), ("oauth2-client-secret", "CSECRET1"), ("oauth2-token-cache", "")))!;

        var result = await hook.ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse("https://example.invalid/x"), Output = new MemoryStream() },
            new TransferHookServices(connector, new RecordedListener(ListenResult.Failed(CurlExitCode.CouldntConnect, "no"))),
            _ => ValueTask.FromResult(TransferResult.Success(0)));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(1, connector.ConnectCount);
        StringAssert.Contains(connection.Written, "Authorization: Basic Y2lkOkNTRUNSRVQx\r\n");
    }

    private static OAuth2Configuration? Read(params (string Name, string Value)[] options) =>
        OAuth2Configuration.Read(OAuth2OptionsTests.Given(options), null);
}
