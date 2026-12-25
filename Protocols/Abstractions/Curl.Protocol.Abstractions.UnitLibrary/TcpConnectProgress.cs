namespace Curl.Protocol.Abstractions;

/// <summary>
/// Whether a pending TCP connect has seen any data, told by the connector, so a race an <c>--alt-svc</c> entry
/// starts with TCP can start its QUIC attempt early when the server has sent nothing at all: curl's soft timeout
/// in <c>lib/cf-https-connect.c</c>, <c>h2 has not seen any data after 100ms, starting h3</c> (measured with
/// curl 8.24.0, BL-7297).
/// </summary>
/// <remarks>A connector that reports nothing leaves the race to wait for the whole happy-eyeballs timeout.</remarks>
public sealed class TcpConnectProgress
{
    private volatile bool _isConnecting;

    private volatile bool _hasReceivedData;

    /// <summary>Gets a value indicating whether the connect is under way and no byte has come from the server.</summary>
    public bool IsAwaitingFirstData => _isConnecting && !_hasReceivedData;

    /// <summary>Records that the connector has started the connect and will report the server's first byte.</summary>
    public void ReportConnecting() => _isConnecting = true;

    /// <summary>Records that a byte came from the server.</summary>
    public void ReportDataReceived() => _hasReceivedData = true;
}
