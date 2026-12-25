using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness finding STD-394 on <see cref="HttpProtocolHandler" />: a response header written over
/// several lines (obsolete line folding) goes to the verbose events as one line, each continuation's
/// blanks cut to a single space, as curl 8.22.0 prints it with <c>-v</c> (BL-6626).
/// </summary>
[TestClass]
public sealed class FitnessStd394Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("X-A: 1\r\n folded\r\n", "< X-A: 1 folded\r\n", DisplayName = "one space")]
    [DataRow("X-B: p\r\n\tq\r\n  r\r\n", "< X-B: p q r\r\n", DisplayName = "tab and two spaces")]
    public async Task ExecuteAsync_ResponseHeaderFoldedOverLines_IsReportedAsOneLine(string headerLines, string expectedEvent)
    {
        byte[] served = Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\n" + headerLines + "Content-Length: 2\r\n\r\nok");
        RecordingTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:23394/hdr"),
            Output = new MemoryStream(),
            Events = events,
        };
        Diagnostics.Arrange("server", headerLines);

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For(new ScriptedConnection(served, 65536)), new SilentAuthenticator()).ExecuteAsync(context);

        Diagnostics.Act("events", string.Join("|", events.Events));
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.Contains(events.Events, expectedEvent);
        Assert.IsFalse(events.Events.Any(line => line.StartsWith("<  ", StringComparison.Ordinal) || line.StartsWith("< \t", StringComparison.Ordinal)));
    }
}
