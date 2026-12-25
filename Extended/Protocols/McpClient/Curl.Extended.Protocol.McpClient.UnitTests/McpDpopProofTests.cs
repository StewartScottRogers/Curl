using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Curl.Extended.Protocol.McpClient.Client;
using Curl.Extended.Protocol.McpClient.StreamableHttp;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.Dpop;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extended.Protocol.McpClient;

/// <summary>With <c>--dpop</c>, every MCP request carries a proof of its own that names it (RFC 9449 section 4.2, ADR-1888).</summary>
[TestClass]
public sealed class McpDpopProofTests
{
    private const string InitializeResult = """{"jsonrpc":"2.0","id":1,"result":{"protocolVersion":"2025-06-18","capabilities":{"tools":{}},"serverInfo":{"name":"s","version":"1"}}}""";
    private const string ToolsResult = """{"jsonrpc":"2.0","id":2,"result":{"tools":[{"name":"a"}]}}""";

    [TestMethod]
    public async Task ExecuteAsync_Dpop_EveryRequestCarriesItsOwnProofNamingItsMethodAndUrl_Rfc9449Section4Point2()
    {
        string directory = Directory.CreateTempSubdirectory("mcp-dpop-").FullName;
        try
        {
            string keyFile = Path.Combine(directory, "key.pem");
            using (var key = ECDsa.Create(ECCurve.NamedCurves.nistP256))
            {
                await File.WriteAllTextAsync(keyFile, key.ExportECPrivateKeyPem());
            }

            ITransferHook dpop = DpopExtension.HookFor(new ExtensionOptionValues(new Dictionary<string, string> { [DpopExtension.Option.Name] = keyFile }))!;
            var connection = new RecordedConnection(
                JsonReply(InitializeResult, "Mcp-Session-Id: s1\r\n")
                + "HTTP/1.1 202 Accepted\r\nContent-Length: 0\r\n\r\n"
                + JsonReply(ToolsResult, string.Empty)
                + "HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n");
            var handler = new McpProtocolHandler(new ScriptedMcpConnector(ConnectResult.Connected(connection)), new ScriptedMcpServerProcessStarter(null));
            var context = new TransferContext
            {
                Url = CurlUrl.Parse("mcp://example.com/secure"),
                Output = new MemoryStream(),
                Http = new HttpRequestOptions { Headers = ["X-Trace: abc"] },
            };

            TransferResult result = await dpop.ExecuteAsync(context, handler.ExecuteAsync);

            Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
            string[] lines = connection.Written.Split("\r\n");
            JsonElement[] proofs = [.. lines.Where(static line => line.StartsWith("DPoP: ", StringComparison.Ordinal)).Select(static line => ClaimsOf(line[6..]))];
            CollectionAssert.AreEqual(new[] { "POST", "POST", "POST", "DELETE" }, proofs.Select(static proof => proof.GetProperty("htm").GetString()).ToArray());
            Assert.IsTrue(proofs.All(static proof => proof.GetProperty("htu").GetString() == "http://example.com/secure"));
            Assert.HasCount(4, proofs.Select(static proof => proof.GetProperty("jti").GetString()).Distinct());
            Assert.AreEqual(4, lines.Count(static line => line == "X-Trace: abc"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static JsonElement ClaimsOf(string proof)
    {
        string claims = proof.Split('.')[1].Replace('-', '+').Replace('_', '/');
        using var json = JsonDocument.Parse(Convert.FromBase64String(claims.PadRight((claims.Length + 3) / 4 * 4, '=')));
        return json.RootElement.Clone();
    }

    private static string JsonReply(string json, string fields) =>
        $"HTTP/1.1 200 OK\r\n{fields}Content-Type: application/json\r\nContent-Length: {Encoding.UTF8.GetByteCount(json)}\r\n\r\n{json}";
}
