using Curl.Extended.Protocol.Syslog.Message;
using Curl.Extended.Protocol.Syslog.Transport.Tcp;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.Transport.Tls;

/// <summary>
/// Sends messages over TLS (RFC 5425), framed by octet counting as over TCP. The connector runs the handshake, so
/// <c>--connect-timeout</c> limits it as well as the TCP connect, with the command line's TLS options and no application
/// protocol: RFC 5425 names none. Completing the channel sends <c>close_notify</c>, ends the sending side and waits a
/// short time for the collector's answer (<see cref="SyslogTlsChannel" />).
/// </summary>
/// <param name="connector">Opens the TLS connection to the collector, through the transfer's proxy.</param>
internal sealed class SyslogTlsTransport(IConnector connector) : ISyslogTransport
{
    /// <inheritdoc />
    public async ValueTask<ISyslogChannel> OpenAsync(string host, int port, ITransferContext context)
    {
        IConnection secure = await SyslogTcpTransport.ConnectAsync(connector, host, port, context, useTls: true).ConfigureAwait(false);
        return new SyslogTlsChannel(secure, context.TimeProvider, context.MaxTime);
    }
}
