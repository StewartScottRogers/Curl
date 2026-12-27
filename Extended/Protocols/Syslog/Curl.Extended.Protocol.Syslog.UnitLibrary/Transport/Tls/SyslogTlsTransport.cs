using Curl.Extended.Protocol.Syslog.Message;
using Curl.Extended.Protocol.Syslog.Transport.Tcp;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.Transport.Tls;

/// <summary>
/// Sends messages over TLS (RFC 5425), framed by octet counting as over TCP. The TLS options are the command line's,
/// held by the shared TLS provider, and no application protocol is offered: RFC 5425 names none. Completing the channel
/// sends <c>close_notify</c> before it closes the connection's sending side.
/// </summary>
/// <param name="connector">Opens the TCP connection to the collector, through the transfer's proxy.</param>
/// <param name="tlsProvider">Runs the handshake on it.</param>
internal sealed class SyslogTlsTransport(IConnector connector, ITlsProvider tlsProvider) : ISyslogTransport
{
    /// <inheritdoc />
    public async ValueTask<ISyslogChannel> OpenAsync(string host, int port, ITransferContext context)
    {
        IConnection plaintext = await SyslogTcpTransport.ConnectAsync(connector, host, port, context).ConfigureAwait(false);
        ConnectResult tls = await tlsProvider.AuthenticateAsClientAsync(plaintext, host, context.Events, [], context.CancellationToken).ConfigureAwait(false);
        if (tls.Connection is not { } secure)
        {
            await plaintext.DisposeAsync().ConfigureAwait(false);
            throw new SyslogException(tls.ExitCode, tls.ErrorMessage!);
        }

        return new SyslogOctetCountingChannel(secure);
    }
}
