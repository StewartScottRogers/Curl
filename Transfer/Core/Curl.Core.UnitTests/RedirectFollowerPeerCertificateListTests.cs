using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Core;

/// <summary>
/// Pins STD-529 under <c>-L</c>: a hop with no handshake of its own leaves the last one's
/// <c>%{certs}</c>, and a later handshake's replace them, as curl 8.24.0's do.
/// </summary>
[TestClass]
public sealed class RedirectFollowerPeerCertificateListTests
{
    private const string Start = "https://127.0.0.1:18907/";

    [TestMethod]
    public async Task FollowAsync_HopWithNoHandshake_KeepsTheEarlierCertificates()
    {
        TransferResult result = await FollowAsync(
            Response(302, "http://127.0.0.1:18907/x", [new byte[] { 1 }]),
            Response(200, null, []));

        CollectionAssert.AreEqual(new byte[] { 1 }, result.Report!.PeerCertificates.Single().ToArray());
    }

    [TestMethod]
    public async Task FollowAsync_HopWithItsOwnHandshake_ReplacesTheCertificates()
    {
        TransferResult result = await FollowAsync(
            Response(302, "https://localhost:18907/x", [new byte[] { 1 }]),
            Response(200, null, [new byte[] { 2 }]));

        CollectionAssert.AreEqual(new byte[] { 2 }, result.Report!.PeerCertificates.Single().ToArray());
    }

    private static TransferResult Response(int status, string? location, ReadOnlyMemory<byte>[] certificates) =>
        TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = status, RedirectUrl = location, PeerCertificates = certificates } };

    private static Task<TransferResult> FollowAsync(params TransferResult[] script) =>
        new RedirectFollower(new ProtocolDispatcher([new ScriptedHandler(script)]))
            .FollowAsync(
                new TransferContext
                {
                    Url = CurlUrl.Parse(Start),
                    Output = Stream.Null,
                    Http = new HttpRequestOptions { FollowRedirects = true },
                    TimeProvider = TimeProvider.System,
                },
                new RedirectPolicy())
            .AsTask();

    /// <summary>Serves http and https, answering each call with the next scripted result.</summary>
    private sealed class ScriptedHandler(TransferResult[] script) : IProtocolHandler
    {
        private int calls;

        public IReadOnlyCollection<string> SupportedSchemes => ["http", "https"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context) => ValueTask.FromResult(script[calls++]);
    }
}
