namespace Curl.Protocol.Abstractions;

/// <summary>
/// How far a QUIC connect has come, told by the connector while the connect is pending, so an
/// <c>--http3</c> race can start its TCP attempt early when the server has sent nothing at all: curl's
/// soft timeout in <c>lib/cf-https-connect.c</c>, <c>h3 has not seen any data after 100ms, starting h2</c>
/// (measured with curl 8.24.0, BL-7280, ADR-1852).
/// </summary>
/// <remarks>A connector that reports nothing leaves the race to wait for the whole happy-eyeballs timeout.</remarks>
public sealed class QuicConnectProgress
{
    private readonly TaskCompletionSource _clientHelloSent = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private volatile bool _hasServerAnswered;

    /// <summary>Gets a task that completes once the connect's first datagrams, its ClientHello, have been sent.</summary>
    public Task ClientHelloSent => _clientHelloSent.Task;

    /// <summary>Gets a value indicating whether any datagram has come from the server, whether or not it could be read.</summary>
    public bool HasServerAnswered => _hasServerAnswered;

    /// <summary>Gets a value indicating whether the ClientHello has been sent and nothing has come back.</summary>
    public bool IsAwaitingFirstAnswer => ClientHelloSent.IsCompleted && !HasServerAnswered;

    /// <summary>Records that the ClientHello has been sent; a later call, for the connect's next address, changes nothing.</summary>
    public void ReportClientHelloSent() => _clientHelloSent.TrySetResult();

    /// <summary>Records that a datagram came from the server.</summary>
    public void ReportServerAnswered() => _hasServerAnswered = true;
}
