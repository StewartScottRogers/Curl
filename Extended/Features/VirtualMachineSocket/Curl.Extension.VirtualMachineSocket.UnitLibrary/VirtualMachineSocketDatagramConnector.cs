using Curl.Protocol.Abstractions;

namespace Curl.Extension.VirtualMachineSocket;

/// <summary>
/// Refuses every datagram socket under <c>--vm-socket</c> (ADR-2062): a vsock or Hyper-V socket carries a byte stream alone, and a
/// datagram sent beside it would reach the URL's host over IP, which the option is given to prevent.
/// </summary>
internal sealed class VirtualMachineSocketDatagramConnector : IDatagramConnector
{
    /// <inheritdoc />
    public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken) =>
        ValueTask.FromResult(DatagramOpenResult.Failed(
            CurlExitCode.CouldntConnect,
            $"--vm-socket carries a byte stream only, so UDP to {host} port {port} is not sent"));
}
