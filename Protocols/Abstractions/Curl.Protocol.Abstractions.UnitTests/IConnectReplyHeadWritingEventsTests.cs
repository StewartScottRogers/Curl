using System.Text;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// Events that wrap a transfer's own for a connect pass the heads of a proxy's CONNECT replies on, so <c>-D</c>
/// keeps them whatever the scheme (BL-7458).
/// </summary>
[TestClass]
public sealed class IConnectReplyHeadWritingEventsTests
{
    private static readonly byte[] Head = "HTTP/1.1 200 Connection established\r\n\r\n"u8.ToArray();

    [TestMethod]
    public async Task WriteConnectReplyHeadAsync_OverEventsWithAHeaderOutput_WritesTheHead()
    {
        HeadCollectingEvents inner = new();

        await new ConnectionOpenedCapturingTransferEvents(inner).WriteConnectReplyHeadAsync(Head, CancellationToken.None);

        CollectionAssert.AreEqual(new[] { Encoding.Latin1.GetString(Head) }, inner.Heads);
    }

    [TestMethod]
    public void WriteConnectReplyHeadAsync_OverEventsWithoutAHeaderOutput_CompletesAtOnce()
    {
        ValueTask written = new ConnectionOpenedCapturingTransferEvents(NoTransferEvents.Instance).WriteConnectReplyHeadAsync(Head, CancellationToken.None);

        Assert.IsTrue(written.IsCompletedSuccessfully);
    }

    [TestMethod]
    public void PassOnAsync_WithoutEvents_CompletesAtOnce() =>
        Assert.IsTrue(IConnectReplyHeadWritingEvents.PassOnAsync(null, Head, CancellationToken.None).IsCompletedSuccessfully);

    private sealed class HeadCollectingEvents : IConnectReplyHeadWritingEvents
    {
        public List<string> Heads { get; } = [];

        public ValueTask WriteConnectReplyHeadAsync(ReadOnlyMemory<byte> head, CancellationToken cancellationToken)
        {
            Heads.Add(Encoding.Latin1.GetString(head.Span));
            return ValueTask.CompletedTask;
        }

        public void ReportInfo(string text) => throw new NotSupportedException();

        public void ReportConnectionOpened(ConnectionOpenedEvent opened) => throw new NotSupportedException();

        public void ReportConnectionReused(ConnectionReusedEvent reused) => throw new NotSupportedException();

        public void ReportTlsHandshake(TlsHandshakeEvent handshake) => throw new NotSupportedException();

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent) => throw new NotSupportedException();

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes) => throw new NotSupportedException();

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes) => throw new NotSupportedException();

        public void ReportDataSent(ReadOnlySpan<byte> bytes) => throw new NotSupportedException();

        public void ReportDataReceived(ReadOnlySpan<byte> bytes) => throw new NotSupportedException();
    }
}
