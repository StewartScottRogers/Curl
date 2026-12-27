using System.Net;
using System.Net.Sockets;
using Curl.Extended.Protocol.Syslog.Message;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.Transport.Udp;

/// <summary>
/// Sends each message as one UDP datagram (RFC 5426) to the host's first address. The socket is not connected, so a
/// port where nothing listens is never reported: syslog has no reply to wait for.
/// </summary>
/// <param name="connector">Opens the datagram channel to the collector.</param>
internal sealed class SyslogUdpTransport(IDatagramConnector connector) : ISyslogTransport
{
    /// <inheritdoc />
    public async ValueTask<ISyslogChannel> OpenAsync(string host, int port, ITransferContext context)
    {
        // Nothing listens on port 0, and Windows takes a datagram sent there without a word; TCP ends with exit 7 too.
        if (port == 0)
        {
            throw new SyslogException(CurlExitCode.CouldntConnect, $"Failed to connect to {host}:0: Could not connect to server");
        }

        DatagramOpenResult open = await connector.OpenAsync(host, port, context.CancellationToken).ConfigureAwait(false);
        IDatagramChannel channel = open.Channel ?? throw new SyslogException(open.ExitCode, open.ErrorMessage!);
        ReportConnectionOpened(context, host, channel, open.ConnectionNumber);
        return new DatagramChannel(channel);
    }

    /// <summary>Reports the opened channel, which <c>-v</c> writes as the <c>Established connection</c> line.</summary>
    private static void ReportConnectionOpened(ITransferContext context, string host, IDatagramChannel channel, long connectionNumber)
    {
        if (channel.ServerEndPoint is IPEndPoint server)
        {
            context.Events.ReportConnectionOpened(new ConnectionOpenedEvent
            {
                HostName = host,
                RemoteEndPoint = server,
                LocalEndPoint = channel.LocalEndPoint as IPEndPoint ?? new IPEndPoint(IPAddress.Any, 0),
                ConnectionNumber = connectionNumber,
            });
        }
    }

    private sealed class DatagramChannel(IDatagramChannel channel) : ISyslogChannel
    {
        public async ValueTask<byte[]> SendAsync(byte[] message, CancellationToken cancellationToken)
        {
            try
            {
                await channel.SendAsync(message, channel.ServerEndPoint, cancellationToken).ConfigureAwait(false);
            }
            catch (SocketException failure)
            {
                throw SyslogSendFailure.Of(failure);
            }
            catch (IOException failure)
            {
                // A datagram tunnelled through a proxy goes over a stream.
                throw SyslogSendFailure.Of(failure);
            }

            return message;
        }

        public ValueTask CompleteAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => channel.DisposeAsync();
    }
}
