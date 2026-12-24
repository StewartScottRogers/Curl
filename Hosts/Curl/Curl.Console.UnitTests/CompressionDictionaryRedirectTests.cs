using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins that <c>--compression-dictionary</c> offers its dictionary hop by hop when <c>-L</c> follows an
/// <c>https</c> redirect: the hook runs around each hop's handler, so the headers it adds to one request are not
/// carried to the next, and a hop to <c>http</c> offers nothing (ADR-1935, RFC 9842 section 8, BL-7343).
/// </summary>
[TestClass]
public sealed class CompressionDictionaryRedirectTests
{
    private const string DictionaryResponse =
        "HTTP/1.1 200 OK\r\nUse-As-Dictionary: match=\"/*\"\r\nContent-Length: 10\r\n\r\ndictionary";
    private const string PlainResponse = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok";

    private readonly MemoryStream standardError = new();
    private string directory = string.Empty;

    [TestInitialize]
    public void CreateDirectory() => directory = Directory.CreateTempSubdirectory("curl-dictionary-redirect-").FullName;

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(directory, recursive: true);

    [TestMethod]
    public async Task RunAsync_HttpsRedirectToHttp_SendsNoDictionaryHeaderToTheHttpHop()
    {
        var requests = await RequestsOfARedirectToAsync("http://example.test/next");

        Assert.Contains("Available-Dictionary: ", requests[0]);
        Assert.Contains("Accept-Encoding: dcb, dcz\r\n", requests[0]);
        Assert.DoesNotContain("Available-Dictionary", requests[1]);
        Assert.DoesNotContain("Dictionary-ID", requests[1]);
        Assert.DoesNotContain("dcb, dcz", requests[1]);
    }

    [TestMethod]
    public async Task RunAsync_HttpsRedirectToHttps_OffersTheDictionaryOnBothHops()
    {
        var requests = await RequestsOfARedirectToAsync("https://example.test/next");

        Assert.Contains("Available-Dictionary: ", requests[0]);
        Assert.Contains("Available-Dictionary: ", requests[1]);
        Assert.Contains("Accept-Encoding: dcb, dcz\r\n", requests[1]);
    }

    /// <summary>
    /// Stores a dictionary from <c>https://example.test/dictionary</c>, then follows a redirect from
    /// <c>https://example.test/start</c> to <paramref name="location" />, and gives the two requests of that chain.
    /// </summary>
    private async Task<string[]> RequestsOfARedirectToAsync(string location)
    {
        await RunAsync(new ScriptedConnector([Encoding.Latin1.GetBytes(DictionaryResponse)]), "https://example.test/dictionary");
        var redirect = $"HTTP/1.1 302 Found\r\nLocation: {location}\r\nContent-Length: 0\r\n\r\n";
        ScriptedConnector server = new([Encoding.Latin1.GetBytes(redirect), Encoding.Latin1.GetBytes(PlainResponse)]);

        await RunAsync(server, "-L", "https://example.test/start");

        var requests = Encoding.Latin1.GetString(server.Written).Split("\r\n\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.HasCount(2, requests);
        return [.. requests.Select(request => request + "\r\n")];
    }

    private async Task RunAsync(ScriptedConnector server, params string[] arguments)
    {
        var exitCode = await CurlComposition.CreateRunner(
                new MemoryStream(),
                standardError,
                new MemoryStream(),
                server,
                new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"))
            .RunAsync(["-sS", "--compression-dictionary", directory, .. arguments]);

        Assert.AreEqual(0, exitCode, Encoding.UTF8.GetString(standardError.ToArray()));
    }
}
