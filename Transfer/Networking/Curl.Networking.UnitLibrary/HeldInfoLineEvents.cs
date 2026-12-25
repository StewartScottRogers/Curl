using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Holds the <c>-v</c> lines reported to it so they can be written later, inside a CONNECT reply's head:
/// curlimages/curl 8.24.0 writes what Negotiate says of a refused token right after the reply's
/// <c>Proxy-Authenticate</c> line (measured, BL-6998). Every other event is dropped, as an
/// authenticator reports none.
/// </summary>
internal sealed class HeldInfoLineEvents : ITransferEvents
{
    private readonly List<string> lines = [];

    /// <summary>Writes the held lines to <paramref name="events" />, in the order they were reported.</summary>
    /// <param name="events">Where the lines go.</param>
    internal void ReportTo(ITransferEvents events)
    {
        foreach (var line in lines)
        {
            events.ReportInfo(line);
        }
    }

    /// <inheritdoc />
    public void ReportInfo(string text) => lines.Add(text);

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
