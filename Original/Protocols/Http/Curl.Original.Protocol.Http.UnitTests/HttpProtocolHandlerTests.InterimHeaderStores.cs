using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <content>
/// STD-620: curl 8.24.0 keeps nothing from the headers of a 1xx response, so its cookie jar, HSTS cache and Alt-Svc
/// cache take the final response's alone (measured on Windows, 2026-12-24).
/// </content>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    [DataRow("100 Continue")]
    [DataRow("102 Processing")]
    [DataRow("103 Early Hints")]
    public async Task ExecuteAsync_InterimResponseWithStoredHeaders_StoresOnlyTheFinalResponses(string interim)
    {
        string head = "HTTP/1.1 " + interim + "\r\nSet-Cookie: eh=1\r\nStrict-Transport-Security: max-age=1\r\nAlt-Svc: h2=\":1\"\r\n\r\n"
            + "HTTP/1.1 200 OK\r\nSet-Cookie: fin=1\r\nStrict-Transport-Security: max-age=2\r\nAlt-Svc: h2=\":2\"\r\nContent-Length: 0\r\n\r\n";
        foreach (int chunkSize in ChunkSizes)
        {
            ScriptedCookieStore cookies = new();
            ScriptedHstsStore hsts = new(legal: true);
            ScriptedAltSvcStore altSvc = new(Array.Empty<AltSvcHeaderOutcome>());
            HttpRequestOptions options = new() { HstsStore = hsts, AltSvcStore = altSvc };

            TransferResult result = await CookieHandler(QueueConnector.For(Connection(head, chunkSize)), cookies)
                .ExecuteAsync(CookieContext("https://localhost:18443/", options));

            Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, $"Chunk size {chunkSize}");
            Assert.AreEqual("fin=1", cookies.Responses.Single().SetCookieHeader, $"Chunk size {chunkSize}");
            Assert.AreEqual("max-age=2", hsts.Responses.Single().HeaderValue, $"Chunk size {chunkSize}");
            Assert.AreEqual("h2=\":2\"", altSvc.Responses.Single().AltSvcHeader, $"Chunk size {chunkSize}");
        }
    }
}
