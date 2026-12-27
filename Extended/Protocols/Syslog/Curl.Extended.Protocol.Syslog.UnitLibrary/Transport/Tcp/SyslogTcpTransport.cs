using Curl.Extended.Protocol.Syslog.Message;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.Transport.Tcp;

/// <summary>Sends messages over one TCP connection, framed by octet counting (RFC 6587).</summary>
/// <param name="connector">Opens the TCP connection to the collector.</param>
internal sealed class SyslogTcpTransport(IConnector connector) : ISyslogTransport
{
    /// <inheritdoc />
    public async ValueTask<ISyslogChannel> OpenAsync(string host, int port, ITransferContext context) =>
        new SyslogOctetCountingChannel(await ConnectAsync(connector, host, port, context).ConfigureAwait(false));

    /// <summary>Connects in clear text to the collector through the transfer's proxy.</summary>
    /// <param name="connector">Opens the connection.</param>
    /// <param name="host">The collector's host.</param>
    /// <param name="port">The collector's port.</param>
    /// <param name="context">The transfer, whose proxy and events the connection takes.</param>
    /// <returns>The open connection.</returns>
    /// <exception cref="SyslogException">The connection failed; the code is the connector's.</exception>
    public static async ValueTask<IConnection> ConnectAsync(IConnector connector, string host, int port, ITransferContext context)
    {
        ConnectTarget target = new(host, port, UseTls: false) { Proxy = context.Proxy, Events = context.Events, DiagnosticLog = context.DiagnosticLog };
        ConnectResult connect = await connector.ConnectAsync(target, context.CancellationToken).ConfigureAwait(false);
        return connect.Connection ?? throw new SyslogException(connect.ExitCode, connect.ErrorMessage!);
    }
}
