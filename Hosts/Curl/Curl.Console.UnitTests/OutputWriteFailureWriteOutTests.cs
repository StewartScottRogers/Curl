using System.Text;
using Curl.Authentication;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.Http;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins the <c>-w</c> values after an <c>-o</c> file that cannot be created ends a transfer with exit 23 (STD-277,
/// BL-6237). Measured on 2026-12-03 with curl 8.23.0 (mingw, Schannel) against a loopback server, <c>-o nodir/x</c>:
/// a <c>302</c> with a 6-byte body prints an empty <c>%{redirect_url}</c> and exit 23 with
/// <c>client returned ERROR on write of 6 bytes</c>; a <c>200</c> with no body prints <c>200</c>, <c>1</c> connection
/// and <c>Failed writing received data to disk/application</c> as <c>%{errormsg}</c>, exit 23 and nothing on stderr.
/// </summary>
[TestClass]
public sealed class OutputWriteFailureWriteOutTests
{
    private const string Url = "http://127.0.0.1:47124/";

    private const string Redirect = "HTTP/1.1 302 Found\r\nLocation: /echo\r\nContent-Length: 6\r\nConnection: close\r\n\r\nmoved\n";

    private const string EmptyOk = "HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";

    private readonly MemoryStream standardError = new();
    private readonly InMemoryFileSystem files = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    /// <summary>The body write that cannot open the file aborts the transfer before curl reads the redirect target.</summary>
    [TestMethod]
    public async Task RunAsync_OutputFileFailsToOpenOnARedirectBody_WritesOutAnEmptyRedirectUrl()
    {
        (int exitCode, string output) = await RunAsync(Redirect, "[%{redirect_url}|%{http_code}]");

        Diagnostics.Assert("exit code", 23, exitCode);
        Assert.AreEqual(23, exitCode);
        Diagnostics.Diff("stdout", "[|302]", output);
        Assert.AreEqual("[|302]", output);
    }

    /// <summary>A bodiless success fails only when the empty file is created: the response still reports.</summary>
    [TestMethod]
    public async Task RunAsync_OutputFileFailsToOpenForAnEmptyBody_WritesOutTheRealResponseAndTheWriteError()
    {
        (int exitCode, string output) = await RunAsync(EmptyOk, "[%{http_code}|%{num_connects}|%{errormsg}]");

        Diagnostics.Assert("exit code", 23, exitCode);
        Assert.AreEqual(23, exitCode);
        Diagnostics.Diff("stdout", "[200|1|Failed writing received data to disk/application]", output);
        Assert.AreEqual("[200|1|Failed writing received data to disk/application]", output);
        Assert.AreEqual(0, standardError.Length);
    }

    private async Task<(int ExitCode, string Output)> RunAsync(string response, string writeOut)
    {
        files.UnwritablePaths.Add("nodir/x");
        MemoryStream standardOutput = new();
        ScriptedConnector server = new([Encoding.Latin1.GetBytes(response)]);
        Diagnostics.Arrange("scripted HTTP response", response);
        IProtocolHandler handler = new HttpProtocolHandler(server, new BasicAndBearerAuthenticator(CredentialEncoding.ForPlatform(isWindows: false)));

        int exitCode;
        using (Diagnostics.Phase("run"))
        {
            exitCode = await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([handler])),
                files,
                files,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: false,
                timeProvider: new ImmediateTimerTimeProvider())
                .RunAsync(["-sS", "-o", "nodir/x", "-w", writeOut, Url]);
        }

        Diagnostics.Act("exit code", exitCode);
        return (exitCode, Encoding.Latin1.GetString(standardOutput.ToArray()));
    }
}
