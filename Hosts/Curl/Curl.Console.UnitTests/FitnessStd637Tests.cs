using System.Text;
using Curl.Authentication;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.Http;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins STD-637 (BL-7500) at the tool: a second <c>-F</c> part that reads standard input fails with exit 26 when standard
/// input is a file, whose size the part had declared; one that reads a pipe is sent (measured with curl 8.24.0).
/// </summary>
[TestClass]
public sealed class FitnessStd637Tests
{
    private const string Url = "http://127.0.0.1:18637/a";

    [TestMethod]
    public async Task RunAsync_TwoPartsReadAFileOnStandardInput_EndsWithExit26()
    {
        MemoryStream standardError = new();

        int exitCode = await RunAsync(new MemoryStream("hello"u8.ToArray()), standardError, ["-sS", "-F", "a=@-", "-F", "b=@-", Url]);

        Assert.AreEqual(26, exitCode);
        Assert.AreEqual("curl: (26) read error getting mime data", Encoding.Latin1.GetString(standardError.ToArray()).TrimEnd());
    }

    [TestMethod]
    public async Task RunAsync_OnePartReadsAPipeOnStandardInput_IsSent()
    {
        MemoryStream standardError = new();

        int exitCode = await RunAsync(new PipedInput(), standardError, ["-sS", "-F", "a=@-", Url]);

        Assert.AreEqual(0, exitCode, Encoding.Latin1.GetString(standardError.ToArray()));
    }

    private static Task<int> RunAsync(Stream standardInput, Stream standardError, string[] arguments)
    {
        HttpProtocolHandler http = new(
            new ScriptedConnector(["HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n"u8.ToArray()]),
            new BasicAndBearerAuthenticator(CredentialEncoding.CommandLineText));
        InMemoryFileSystem files = new();
        return new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http])),
                files,
                files,
                new MemoryStream(),
                standardError,
                standardInput,
                runsOnWindows: false,
                writesProgressMeter: false)
            .RunAsync(arguments);
    }

    /// <summary>Standard input read through a pipe, which cannot seek.</summary>
    private sealed class PipedInput() : MemoryStream("hello"u8.ToArray())
    {
        public override bool CanSeek => false;
    }
}
