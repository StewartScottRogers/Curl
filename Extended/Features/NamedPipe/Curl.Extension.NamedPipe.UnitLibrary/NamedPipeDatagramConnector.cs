using Curl.Protocol.Abstractions;

namespace Curl.Extension.NamedPipe;

/// <summary>
/// Refuses every datagram socket under <c>--npipe</c> (ADR-2062): a named pipe carries a byte stream alone, and a
/// datagram sent beside it would reach the URL's host over IP, which the option is given to prevent.
/// </summary>
internal sealed class NamedPipeDatagramConnector : IDatagramConnector
{
    /// <inheritdoc />
    public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken) =>
        ValueTask.FromResult(DatagramOpenResult.Failed(
            CurlExitCode.CouldntConnect,
            $"--npipe carries a byte stream only, so UDP to {host} port {port} is not sent"));
}
