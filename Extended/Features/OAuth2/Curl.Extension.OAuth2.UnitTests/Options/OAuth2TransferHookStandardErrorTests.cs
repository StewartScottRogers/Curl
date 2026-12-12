using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.OAuth2.Flows;
using Curl.Extension.OAuth2.Http;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.OAuth2.Options;

/// <summary>
/// Pins ADR-1634: the <c>--oauth2-device</c> sign-in line goes to the transfer's <see cref="TransferHookServices.StandardError" />,
/// the run's own standard error (the <c>curl</c> tool's <c>standardError</c> in curl-mcp), and never to the process's.
/// </summary>
[TestClass]
public sealed class OAuth2TransferHookStandardErrorTests
{
    [TestMethod]
    public async Task ExecuteAsync_DeviceFlow_WritesTheSignInLineToTheServicesStandardError()
    {
        var connector = new QueuedConnector(
            new RecordedConnection(FlowResponses.Json("""{"device_code":"DC","user_code":"WDJB-MJHT","verification_uri":"https://example.com/device","expires_in":1800,"interval":5}""")),
            new RecordedConnection(FlowResponses.Token()));
        var standardError = new StringWriter();
        var hook = OAuth2Options.ActivatedBy(OAuth2OptionsTests.Given(
            ("oauth2-device", "https://server.example.com/token"), ("oauth2-device-url", "https://server.example.com/device"), ("oauth2-client-id", "cid"), ("oauth2-token-cache", "")))!;

        var result = await hook.ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse("https://example.invalid/x"), Output = new MemoryStream(), TimeProvider = new AdvancingTimeProvider(DateTimeOffset.UnixEpoch) },
            new TransferHookServices(connector, new RecordedListener(ListenResult.Failed(CurlExitCode.CouldntConnect, "no"))) { StandardError = standardError },
            _ => ValueTask.FromResult(TransferResult.Success(0)));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("To sign in, open https://example.com/device and enter the code WDJB-MJHT\n", standardError.ToString());
    }
}
