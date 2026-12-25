using System.Security.Cryptography;
using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.Composition;
using Curl.Protocol.Abstractions;

namespace Curl.Api.Composition;

/// <summary>
/// The response headers reach <see cref="CurlResponse.Headers"/> under <c>dpop</c>, which holds each response back and
/// hands its head on in one write (BL-7338, the Surly book's report of 2026-12-24): the real managed engine and the real
/// hook, with an in-process stand-in in place of curl's HTTP handler, so nothing is sent.
/// </summary>
[TestClass]
public sealed class CurlClientDpopResponseHeadersTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(200, false)]
    [DataRow(401, false)]
    [DataRow(200, true)]
    public async Task SendAsync_WithDpop_GivesTheResponseHeadersOfTheAnswerKept(int status, bool asksForANonceFirst)
    {
        string keyFile = Path.Combine(Path.GetTempPath(), $"curl-api-bl7338-{Guid.NewGuid():N}.pem");
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        await File.WriteAllTextAsync(keyFile, key.ExportPkcs8PrivateKeyPem(), TestContext.CancellationToken);
        try
        {
            StandIn server = new(status, asksForANonceFirst);
            ExtensionHookActivation hooks = new([values => ThroughStandIn(values, server)], [], [], []);
            await using CurlClient client = CurlClient.Create(new CurlClientOptions(), _ => null, _ => [], hooks);
            CurlRequest request = new(HttpMethod.Get, "http://127.0.0.1:9/r") { ExtensionOptions = [new("dpop", keyFile)] };

            CurlResponse response = await client.SendAsync(request, TestContext.CancellationToken);
            await response.Body.DisposeAsync();

            Assert.AreEqual(asksForANonceFirst ? 2 : 1, server.Requests);
            Assert.AreEqual(status, response.StatusCode);
            CollectionAssert.AreEqual(new KeyValuePair<string, string>[] { new("WWW-Authenticate", "DPoP"), new("X-Last", "1") }, response.Headers.ToArray());
        }
        finally
        {
            File.Delete(keyFile);
        }
    }

    private static ITransferHook? ThroughStandIn(ExtensionOptionValues values, StandIn server) =>
        ExtensionTransferHookCatalogue.Entries.Select(activate => activate(values)).FirstOrDefault(hook => hook is not null) is { } dpop
            ? new StandInHook(dpop, server)
            : null;

    /// <summary>The dpop hook with the stand-in as the rest of curl's transfer.</summary>
    private sealed class StandInHook(ITransferHook dpop, StandIn server) : ITransferHook
    {
        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next) =>
            dpop.ExecuteAsync(context, server.AnswerAsync);
    }

    /// <summary>A server that writes its head a line at a time, as curl's HTTP handler does, after a nonce demand when asked for one.</summary>
    private sealed class StandIn(int status, bool asksForANonceFirst)
    {
        public int Requests { get; private set; }

        public async ValueTask<TransferResult> AnswerAsync(ITransferContext context)
        {
            bool demands = ++Requests == 1 && asksForANonceFirst;
            int answered = demands ? 401 : status;
            KeyValuePair<string, string>[] fields = demands
                ? [new("WWW-Authenticate", "DPoP error=\"use_dpop_nonce\""), new("DPoP-Nonce", "n")]
                : [new("WWW-Authenticate", "DPoP"), new("X-Last", "1")];
            foreach (string line in (string[])[$"HTTP/1.1 {answered} R", .. fields.Select(field => $"{field.Key}: {field.Value}"), string.Empty])
            {
                await context.HeaderOutput!.WriteAsync(Encoding.ASCII.GetBytes(line + "\r\n"));
            }

            return TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = answered, ResponseHeaders = fields } };
        }
    }
}
