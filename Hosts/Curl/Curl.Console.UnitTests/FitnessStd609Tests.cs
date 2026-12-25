using System.Text;
using Curl.Authentication;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.Http;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins STD-609 (BL-7173): under <c>-L -O -J</c> a non-ASCII name taken from <c>Location</c> keeps its bytes, read as
/// UTF-8 as a <c>Content-Disposition</c> name is (ADR-1850).
/// </summary>
[TestClass]
public sealed class FitnessStd609Tests
{
    private const string Url = "http://127.0.0.1:18609/u";

    private readonly MemoryStream standardError = new();

    private readonly InMemoryFileSystem files = new();

    [TestMethod]
    [DataRow("été.txt")]
    [DataRow("日本.zip")]
    public async Task RunAsync_Utf8LocationName_SavesTheBodyUnderThatName(string fileName)
    {
        string wire = Encoding.Latin1.GetString(Encoding.UTF8.GetBytes(fileName));

        int exitCode = await RunAsync(
            "HTTP/1.1 302 F\r\nLocation: /" + wire + "\r\nContent-Length: 0\r\n\r\n",
            "HTTP/1.1 200 OK\r\nContent-Length: 4\r\n\r\nnew\n");

        Assert.AreEqual(0, exitCode, Encoding.UTF8.GetString(standardError.ToArray()));
        Assert.AreEqual(fileName, string.Join(",", files.Written.Keys));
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
