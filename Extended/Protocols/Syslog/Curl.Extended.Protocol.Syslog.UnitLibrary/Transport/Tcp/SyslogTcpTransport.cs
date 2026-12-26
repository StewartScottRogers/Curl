using Curl.Extended.Protocol.Syslog.Message;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.Transport.Tcp;

/// <summary>Sends every message of a transfer over one TCP connection (RFC 6587), through the transfer's proxy if any.</summary>
/// <param name="connector">Connects to the collector.</param>
internal sealed class SyslogTcpTransport(IConnector connector) : ISyslogTransport
{
    /// <inheritdoc />
    public async ValueTask<ISyslogChannel> OpenAsync(string host, int port, ITransferContext context)
    {
        ConnectTarget target = new(host, port, UseTls: false) { Proxy = context.Proxy };
        ConnectResult connect = await connector.ConnectAsync(target, context.CancellationToken).ConfigureAwait(false);
        return connect.Connection is { } connection
            ? new SyslogOctetCountingChannel(connection)
            : throw new SyslogException(connect.ExitCode, connect.ErrorMessage!);
    }
}
