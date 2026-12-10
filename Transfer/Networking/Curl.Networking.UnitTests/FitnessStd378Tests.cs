using Curl.Networking.Fakes;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// STD-378 (fitness review 2026-12-08T2149, BL-6565): curl 8.23.0 writes no
/// <c>CONNECT responded chunked</c> line after a chunked CONNECT reply's <c>Transfer-Encoding</c> line.
/// </summary>
[TestClass]
public sealed class FitnessStd378Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(407, "Transfer-Encoding: chunked\r\n", DisplayName = "a chunked 407")]
    [DataRow(403, "transfer-encoding: gzip, Chunked", DisplayName = "a 403, chunked last, no line feed")]
    [DataRow(101, "Transfer-Encoding: chunked\r\n", DisplayName = "a 101")]
    public void ReportReplyHead_AfterAChunkedTransferEncodingLine_WritesNoRespondedChunkedLine(int statusCode, string field)
    {
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("status code", statusCode);
        Diagnostics.Arrange("field", field.TrimEnd('\r', '\n'));

        ConnectTunnelVerboseLines.ReportReplyHead(events, System.Text.Encoding.Latin1.GetBytes($"HTTP/1.1 {statusCode} X\r\n{field}"), statusCode, null);

        Diagnostics.Act("transcript", string.Join(" | ", events.Transcript));
        CollectionAssert.AreEqual(
            new[] { $"< HTTP/1.1 {statusCode} X", "< " + field.TrimEnd('\r', '\n') },
            events.Transcript);
    }
}
