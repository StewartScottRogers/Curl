using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// CGR-201 gave Windows the exit 1 of a curl built without HTTP/2 for an <c>HTTP/2 200 OK</c> status line over HTTP/1.1.
/// Curl has HTTP/2 and HTTP/3 on Windows and curl 8.24.0's official build there has both, so the answer is now exit 8 on every
/// platform (measured, BL-7572, ADR-2030).
/// </summary>
[TestClass]
public sealed class Cgr201Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("HTTP/2 200 OK", false, "Version mismatch (from HTTP/1 to HTTP/2)", DisplayName = "HTTP/2 200")]
    [DataRow("HTTP/2 101 OK", false, "Version mismatch (from HTTP/1 to HTTP/2)", DisplayName = "HTTP/2 101")]
    [DataRow("HTTP/3 200 OK", false, "Version mismatch (from HTTP/1 to HTTP/3)", DisplayName = "HTTP/3 200")]
    [DataRow("HTTP/2 200 OK", true, "Version mismatch (from HTTP/1 to HTTP/2)", DisplayName = "HTTP/2 200 after an h2c upgrade was asked")]
    [DataRow("HTTP/3 200 OK", true, "Version mismatch (from HTTP/1 to HTTP/3)", DisplayName = "HTTP/3 200 after an h2c upgrade was asked")]
    public async Task ReadAsync_Http2OrHttp3AsTheFirstStatusLineOverHttp1_IsExit8OnEveryPlatform(string statusLine, bool asksH2cUpgrade, string message)
    {
        ScriptedConnection connection = new(Encoding.Latin1.GetBytes(statusLine + "\r\nContent-Length: 2\r\n\r\nok"), 65536);
        Diagnostics.Arrange("status line", statusLine);

        HttpTransferException thrown = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            async () => await new HttpResponseHeadReader(connection) { AsksH2cUpgrade = asksH2cUpgrade }.ReadAsync(CancellationToken.None));

        Diagnostics.Assert("exit code", CurlExitCode.WeirdServerReply, thrown.ExitCode);
        Assert.AreEqual(CurlExitCode.WeirdServerReply, thrown.ExitCode);
        Assert.AreEqual(message, thrown.Message);
    }
}
