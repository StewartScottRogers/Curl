using Curl.Protocol.Abstractions;

namespace Curl.Networking.Fakes;

/// <summary>
/// An <see cref="IConnectReplyHeadWritingEvents" /> that records every CONNECT reply head it
/// is given, as Latin-1 text, and ignores every other event.
/// </summary>
public sealed class HeadRecordingTransferEvents : IConnectReplyHeadWritingEvents
{
    /// <summary>Gets every <see cref="WriteConnectReplyHeadAsync" /> head, in order.</summary>
    public List<string> Heads { get; } = [];

    /// <summary>Gets every <see cref="ReportResponseHeader" /> line, the <c>-v</c> <c>&lt; </c> lines, in order.</summary>
    public List<string> ResponseHeaderLines { get; } = [];

    /// <summary>Gets what a head's write does once the head is recorded: completes at once unless set.</summary>
    public Func<ValueTask> Write { get; init; } = static () => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask WriteConnectReplyHeadAsync(ReadOnlyMemory<byte> head, CancellationToken cancellationToken)
    {
        Heads.Add(System.Text.Encoding.Latin1.GetString(head.Span));
        return Write();
    }

    /// <inheritdoc />
    public void ReportInfo(string text)
    {
    }

    /// <inheritdoc />
    public void ReportConnectionOpened(ConnectionOpenedEvent opened)
    {
    }

    /// <inheritdoc />
    public void ReportConnectionReused(ConnectionReusedEvent reused)
    {
    }

    /// <inheritdoc />
    public void ReportTlsHandshake(TlsHandshakeEvent handshake)
    {
    }

    /// <inheritdoc />
    public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent)
    {
    }

    /// <inheritdoc />
    public void ReportRequestHeader(ReadOnlySpan<byte> bytes)
    {
    }

    /// <inheritdoc />
    public void ReportResponseHeader(ReadOnlySpan<byte> bytes)
    {
        ResponseHeaderLines.Add(System.Text.Encoding.Latin1.GetString(bytes));
    }

    /// <inheritdoc />
    public void ReportDataSent(ReadOnlySpan<byte> bytes)
    {
    }

    /// <inheritdoc />
    public void ReportDataReceived(ReadOnlySpan<byte> bytes)
    {
    }
}
