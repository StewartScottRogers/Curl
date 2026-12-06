using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.OAuth2.Flows;
using Curl.Extension.OAuth2.Http;
using Curl.Extension.OAuth2.Options;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.OAuth2;

/// <summary>
/// Pins EXT-155: the flow's token reaches the storage schemes that read <c>--oauth2-bearer</c> (az, abfs, abfss, gs) as
/// their bearer token, and the schemes that send no bearer token (s3, oci) refuse the flow before any token is asked for (RFC 6750 §2.1).
/// </summary>
[TestClass]
public sealed class FitnessExt155Tests
{
    [TestMethod]
    [DataRow("az://127.0.0.1:26011/acct/ctr/oa")]
    [DataRow("gs://bkt/oa")]
    [DataRow("abfs://fs@acct/oa")]
    [DataRow("ABFSS://fs@acct/oa")]
    public async Task ExecuteAsync_SchemeReadingTheBearerOption_GivesItTheFlowsTokenAsItsBearerToken(string url)
    {
        var connector = new QueuedConnector(new RecordedConnection(FlowResponses.Token("ACCESSTOK-1")));
        ITransferContext? sent = null;

        var result = await Hook().ExecuteAsync(Context(url), Services(connector), context =>
        {
            sent = context;
            return ValueTask.FromResult(TransferResult.Success(0));
        });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("ACCESSTOK-1", sent!.Http!.BearerToken);
        CollectionAssert.AreEqual(new[] { "X-Own: 1" }, sent.Http.Headers.ToArray());
    }

    [TestMethod]
    [DataRow("s3://bkt/o")]
    [DataRow("oci://registry.example.com/repo:tag")]
    public async Task ExecuteAsync_SchemeSendingNoBearerToken_FailsNamingTheOptionAndAsksNoEndpoint(string url)
    {
        var connector = new QueuedConnector(new RecordedConnection(FlowResponses.Token("ACCESSTOK-1")));

        var result = await Hook().ExecuteAsync(Context(url), Services(connector), NeverSent);

        Assert.AreEqual(CurlExitCode.FailedInit, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "--oauth2-client-credentials");
        Assert.AreEqual(0, connector.ConnectCount);
    }

    [TestMethod]
    public async Task ExecuteAsync_SchemeReadingTheBearerOptionWithADpopKey_FailsAndAsksNoEndpoint()
    {
        var connector = new QueuedConnector(new RecordedConnection(FlowResponses.Token("ACCESSTOK-1")));
        var services = new TransferHookServices(connector, new RecordedListener(ListenResult.Failed(CurlExitCode.CouldntConnect, "no")))
        {
            DpopKeySource = new FakeSource(),
        };

        var result = await Hook().ExecuteAsync(Context("az://acct/ctr/b"), services, NeverSent);

        Assert.AreEqual(CurlExitCode.FailedInit, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "--dpop");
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

    private static TransferHookServices Services(IConnector connector) =>
        new(connector, new RecordedListener(ListenResult.Failed(CurlExitCode.CouldntConnect, "no")));

    private static TransferContext Context(string url) => new()
    {
        Url = CurlUrl.Parse(url),
        Output = new MemoryStream(),
        Http = new Curl.Protocol.Abstractions.HttpRequestOptions { Headers = ["X-Own: 1"] },
    };

    private static ValueTask<TransferResult> NeverSent(ITransferContext context) => throw new AssertFailedException("The transfer was sent.");

    private sealed class FakeSource : IDpopKeySource
    {
        public ValueTask<IDpopKey?> ReadDpopKeyAsync(CancellationToken cancellationToken) => ValueTask.FromResult<IDpopKey?>(new FakeKey());
    }

    private sealed class FakeKey : IDpopKey
    {
        public string Thumbprint => "thumb";

        public string ProofForPost(Uri target, DateTimeOffset issuedAt, string? nonce) => "proof";
    }
}
