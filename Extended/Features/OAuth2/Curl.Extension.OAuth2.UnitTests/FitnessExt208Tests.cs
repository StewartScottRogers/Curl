using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.OAuth2.Flows;
using Curl.Extension.OAuth2.Http;
using Curl.Extension.OAuth2.Options;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.OAuth2;

/// <summary>
/// Pins EXT-208: a handler that can never be handed an authorization (the plugin protocol's helper) makes the flow refuse the
/// transfer with exit 4 naming the flow option the user gave, before the token endpoint is asked.
/// </summary>
[TestClass]
public sealed class FitnessExt208Tests
{
    [TestMethod]
    public async Task ExecuteAsync_HandlerRefusingEveryAuthorization_FailsNamingTheFlowOptionAndAsksNoEndpoint()
    {
        var connector = new QueuedConnector(new RecordedConnection(FlowResponses.Token("ACCESSTOK-1")));
        var services = new TransferHookServices(connector, new RecordedListener(ListenResult.Failed(CurlExitCode.CouldntConnect, "no")))
        {
            HandlerRefusesAuthorization = true,
        };

        var result = await Hook().ExecuteAsync(Context(), services, NeverSent);

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        Assert.AreEqual("r7ok:// cannot take --oauth2-client-credentials: a curl-proto helper cannot be handed an authorization", result.ErrorMessage);
        Assert.AreEqual(0, connector.ConnectCount);
    }

    private static OAuth2TransferHook Hook() => new(
        new OAuth2Configuration(
            OAuth2FlowKind.ClientCredentials,
            new OAuth2FlowRequest(new Uri("https://server.example.com/token"), new Wire.OAuth2Client("cid", "CS", Wire.OAuth2ClientAuthentication.Basic), null),
            null,
            0,
            null),
        null,
        TextWriter.Null,
        count => new byte[count]);

    private static TransferContext Context() => new()
    {
        Url = CurlUrl.Parse("r7ok://host/p"),
        Output = new MemoryStream(),
        Http = new Curl.Protocol.Abstractions.HttpRequestOptions { Headers = ["X-Own: 1"] },
    };

    private static ValueTask<TransferResult> NeverSent(ITransferContext context) => throw new AssertFailedException("The transfer was sent.");
}
