using System.Text;
using Curl.Authentication;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.Http;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins STD-606 (BL-7171): under <c>-L -O -J</c> a redirect whose <c>Location</c> names no file keeps the name the URL
/// gave, and the body is saved there. Measured with curl 8.24.0 on Windows on 2026-12-23.
/// </summary>
[TestClass]
public sealed class FitnessStd606Tests
{
    private const string Url = "http://127.0.0.1:18606/s";

    private readonly MemoryStream standardError = new();

    private readonly InMemoryFileSystem files = new();

    [TestMethod]
    [DataRow("Location: /x/", "s")]
    [DataRow("Location: /", "s")]
    [DataRow("Location: /a\\b", "b")]
    public async Task RunAsync_RedirectFollowed_SavesTheBodyUnderTheNameCurlUses(string location, string fileName)
    {
        int exitCode = await RunAsync(
            "HTTP/1.1 302 F\r\n" + location + "\r\nContent-Length: 0\r\n\r\n",
            "HTTP/1.1 200 OK\r\nContent-Length: 4\r\n\r\nnew\n");

        Assert.AreEqual(0, exitCode, Encoding.UTF8.GetString(standardError.ToArray()));
        Assert.AreEqual(fileName, string.Join(",", files.Written.Keys));
        Assert.AreEqual("new\n", Encoding.ASCII.GetString(files.Written[fileName].ToArray()));
    }

    [TestMethod]
    public async Task RunAsync_EmptyLocation_IsNotFollowedAndLeavesTheUrlsNameEmpty()
    {
        int exitCode = await RunAsync("HTTP/1.1 302 F\r\nLocation:\r\nContent-Length: 0\r\n\r\n");

        Assert.AreEqual(0, exitCode, Encoding.UTF8.GetString(standardError.ToArray()));
        Assert.AreEqual("s", string.Join(",", files.Written.Keys));
        Assert.AreEqual(0, files.Written["s"].ToArray().Length);
    }

    private Task<int> RunAsync(params string[] responses)
    {
        ScriptedConnector server = new(responses.Select(Encoding.Latin1.GetBytes));
        HttpProtocolHandler http = new(server, new BasicAndBearerAuthenticator(CredentialEncoding.CommandLineText));
        return new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http])),
                files,
                files,
                new MemoryStream(),
                standardError,
                new MemoryStream(),
                false,
                outputPaths: files)
            .RunAsync(["-sS", "-LOJ", Url]);
    }
}
