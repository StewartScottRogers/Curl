using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.OAuth2.Flows;
using Curl.Extension.OAuth2.Http;
using Curl.Extension.OAuth2.Options;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.OAuth2;

/// <summary>
/// Pins that an OAuth 2.0 flow never adds its own <c>Authorization</c> header beside one <c>-H</c> gives: a header of the same
/// name wins over a generated one, so the request carries one <c>Authorization</c> field (RFC 9110 §11.6.2, EXT-136).
/// </summary>
[TestClass]
public sealed class OAuth2AuthorizationHeaderConflictTests
{
    [TestMethod]
    [DataRow("Authorization: Bearer HDRTOK7")]
    [DataRow("authorization:Bearer HDRTOK7")]
    [DataRow("Authorization;")]
    [DataRow("Authorization:")]
    [DataRow(" Authorization : Bearer HDRTOK7")]
    public async Task ExecuteAsync_AnAuthorizationHeaderGiven_SendsTheTransferAsItIsAndAsksNoEndpoint(string header)
    {
        var connector = new QueuedConnector(new RecordedConnection(FlowResponses.Token("ACCESSTOK-9")));
        List<string> sent = [];

        var result = await Hook().ExecuteAsync(Context(header), Services(connector), context =>
        {
            sent.AddRange(context.Http!.Headers);
            return ValueTask.FromResult(TransferResult.Success(0));
        });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(new[] { "X-Own: 1", header }, sent);
        Assert.AreEqual(0, connector.ConnectCount);
    }

    [TestMethod]
    [DataRow("Authorization-Extra: x")]
    [DataRow("X-Authorization: x")]
    public async Task ExecuteAsync_AHeaderNamedLikeAuthorizationOnly_StillSendsTheToken(string header)
    {
        var connector = new QueuedConnector(new RecordedConnection(FlowResponses.Token("ACCESSTOK-9")));
        List<string> sent = [];

        await Hook().ExecuteAsync(Context(header), Services(connector), context =>
        {
            sent.AddRange(context.Http!.Headers);
            return ValueTask.FromResult(TransferResult.Success(0));
        });

        CollectionAssert.AreEqual(new[] { "X-Own: 1", header, "Authorization: Bearer ACCESSTOK-9" }, sent);
    }

    private static OAuth2TransferHook Hook() => new(
        new OAuth2Configuration(
            OAuth2FlowKind.ClientCredentials,
            new OAuth2FlowRequest(new Uri("https://server.example.com/token"), new Wire.OAuth2Client("cid", null, Wire.OAuth2ClientAuthentication.Basic), null),
            null,
            0,
            null),
        null,
        TextWriter.Null,
        count => new byte[count]);

    private static TransferHookServices Services(IConnector connector) =>
        new(connector, new RecordedListener(ListenResult.Failed(CurlExitCode.CouldntConnect, "no")));

    private static TransferContext Context(string header) => new()
    {
        Url = CurlUrl.Parse("https://api.example.com/res"),
        Output = new MemoryStream(),
        Http = new Curl.Protocol.Abstractions.HttpRequestOptions { Headers = ["X-Own: 1", header] },
    };
}
