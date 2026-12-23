using System.Text;
using Curl.Authentication;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.Http;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins the request line of a URL typed with lower-case percent escapes: curl 8.24.0 sent
/// <c>http://127.0.0.1:18711/%7ea?%3d</c> as <c>GET /%7Ea?%3d</c>, the path's escapes in upper case and
/// the query as typed, and through <c>-x</c> kept the path as typed too (measured on Windows with
/// <c>Record-CurlExchange.ps1</c>, BL-7136; ADR-0911).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerUrlPathEscapeTests
{
    private const string Ok = "HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n";

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly InMemoryFileSystem outputFiles = new();

    [TestMethod]
    public async Task RunAsync_PathWithLowerCaseEscapes_SendsThemUpperCasedAndTheQueryAsTyped()
    {
        string requestLine = await RequestLineAsync("-sS", "http://127.0.0.1:18711/%7ea?%3d");

        Assert.AreEqual("GET /%7Ea?%3d HTTP/1.1", requestLine);
    }

    [TestMethod]
    public async Task RunAsync_PathWithLowerCaseEscapesThroughAForwardProxy_KeepsThemAsTyped()
    {
        string requestLine = await RequestLineAsync("-sS", "-x", "127.0.0.1:18712", "http://h.example/%7ea?%3d");

        Assert.AreEqual("GET http://h.example/%7ea?%3d HTTP/1.1", requestLine);
    }

    private async Task<string> RequestLineAsync(params string[] arguments)
    {
        ScriptedConnector server = new([Encoding.Latin1.GetBytes(Ok)]);
        HttpProtocolHandler http = new(server, new BasicAndBearerAuthenticator(CredentialEncoding.CommandLineText));

        int exitCode = await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http])),
                outputFiles,
                outputFiles,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: false)
            .RunAsync(arguments);

        Assert.AreEqual(0, exitCode, Encoding.UTF8.GetString(standardError.ToArray()));
        return Encoding.Latin1.GetString(server.Written).Split("\r\n")[0];
    }
}
