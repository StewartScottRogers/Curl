using System.Globalization;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.Transport.Tcp;

/// <summary>
/// Sends messages on a stream connection, each framed by octet counting (RFC 6587 section 3.4.1, and RFC 5425 section
/// 4.3 over TLS): the message's length in decimal, a space, the message.
/// </summary>
/// <param name="connection">The open connection, which disposing the channel closes.</param>
internal sealed class SyslogOctetCountingChannel(IConnection connection) : ISyslogChannel
{
    /// <inheritdoc />
    public async ValueTask<byte[]> SendAsync(byte[] message, CancellationToken cancellationToken)
    {
        byte[] length = Encoding.ASCII.GetBytes(message.Length.ToString(CultureInfo.InvariantCulture) + " ");
        byte[] frame = [.. length, .. message];
        try
        {
            await connection.WriteAsync(frame, cancellationToken).ConfigureAwait(false);
            await connection.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException failure)
        {
            throw SyslogSendFailure.Of(failure);
        }

        return frame;
    }

    /// <inheritdoc />
    public async ValueTask CompleteAsync(CancellationToken cancellationToken)
    {
        try
        {
            await connection.ShutDownSendingAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException failure)
        {
            throw SyslogSendFailure.Of(failure);
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync() => connection.DisposeAsync();
}
