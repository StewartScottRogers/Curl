using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Curl.Extended.Protocol.SignalR.Transport;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.Dpop;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extended.Protocol.SignalR.Client;

/// <summary>With <c>--dpop</c>, every SignalR request carries a proof of its own that names it (RFC 9449 section 4.2, ADR-1888).</summary>
[TestClass]
public sealed class SignalRDpopProofTests
{
    private const string NegotiateBody =
        "{\"connectionToken\":\"tok\",\"connectionId\":\"cid\",\"negotiateVersion\":1,\"availableTransports\":[{\"transport\":\"WebSockets\",\"transferFormats\":[\"Text\"]}]}";

    [TestMethod]
    public async Task ExecuteAsync_DpopWithARedirectedNegotiate_EveryRequestCarriesItsOwnProofNamingItsMethodAndUrl_Rfc9449Section4Point2()
    {
        string directory = Directory.CreateTempSubdirectory("signalr-dpop-").FullName;
        try
        {
            string keyFile = Path.Combine(directory, "key.pem");
            using (var key = ECDsa.Create(ECCurve.NamedCurves.nistP256))
            {
                await File.WriteAllTextAsync(keyFile, key.ExportECPrivateKeyPem());
            }

            ITransferHook dpop = DpopExtension.HookFor(new ExtensionOptionValues(new Dictionary<string, string> { [DpopExtension.Option.Name] = keyFile }))!;
            ScriptedConnection redirect = Reply("{\"url\":\"http://example.com/elsewhere\"}");
            ScriptedConnection negotiate = Reply(NegotiateBody);
            ScriptedConnection webSocket = new(
                [.. Encoding.Latin1.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: "
                    + SignalRWebSocketUpgrade.AcceptFor(Convert.ToBase64String(new byte[16])) + "\r\n\r\n"),
                    0x88, 0x02, 0x03, 0xE8]);
            var handler = new SignalRProtocolHandler(
                new ScriptedConnector(ConnectResult.Connected(redirect), ConnectResult.Connected(negotiate), ConnectResult.Connected(webSocket)),
                new RepeatingRandomSource(0));
            var context = new TransferContext
            {
                Url = CurlUrl.Parse("signalr://example.com/hub"),
                Output = new MemoryStream(),
                Http = new HttpRequestOptions { Headers = ["X-Trace: abc"] },
            };

            await dpop.ExecuteAsync(context, handler.ExecuteAsync);

            string[][] requests = [redirect.WrittenText.Split("\r\n"), negotiate.WrittenText.Split("\r\n"), webSocket.WrittenText.Split("\r\n")];
            JsonElement[] proofs = [.. requests.Select(static lines => ClaimsOf(lines.Single(static line => line.StartsWith("DPoP: ", StringComparison.Ordinal))[6..]))];
            CollectionAssert.AreEqual(new[] { "POST", "POST", "GET" }, proofs.Select(static proof => proof.GetProperty("htm").GetString()).ToArray());
            CollectionAssert.AreEqual(
                new[] { "http://example.com/hub/negotiate", "http://example.com/elsewhere/negotiate", "http://example.com/elsewhere" },
                proofs.Select(static proof => proof.GetProperty("htu").GetString()).ToArray());
            Assert.HasCount(3, proofs.Select(static proof => proof.GetProperty("jti").GetString()).Distinct());
            Assert.IsTrue(requests.All(static lines => lines.Contains("X-Trace: abc")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task NegotiateAsync_ARedirectWithNoFieldsOfItsOwn_SendsTheOnesTheSignerGives()
    {
        ScriptedConnection redirect = Reply("{\"url\":\"http://example.com/elsewhere\"}");
        ScriptedConnection negotiate = Reply(NegotiateBody);
        var connections = new Queue<ScriptedConnection>([redirect, negotiate]);
        var negotiator = new SignalRNegotiator(
            (_, _) => ValueTask.FromResult<IConnection>(connections.Dequeue()),
            signRedirectedRequest: (url, fields) => [.. fields, new("X-Signed", url.AbsolutePath)]);

        await negotiator.NegotiateAsync(new Uri("http://example.com/hub"), CancellationToken.None);

        StringAssert.Contains(negotiate.WrittenText, "\r\nX-Signed: /elsewhere/negotiate\r\n");
        Assert.IsFalse(redirect.WrittenText.Contains("X-Signed", StringComparison.Ordinal));
    }

    private static ScriptedConnection Reply(string body) =>
        ScriptedConnection.FromText($"HTTP/1.1 200 OK\r\nContent-Length: {body.Length}\r\n\r\n{body}");

    private static JsonElement ClaimsOf(string proof)
    {
        string claims = proof.Split('.')[1].Replace('-', '+').Replace('_', '/');
        using var json = JsonDocument.Parse(Convert.FromBase64String(claims.PadRight((claims.Length + 3) / 4 * 4, '=')));
        return json.RootElement.Clone();
    }
}
