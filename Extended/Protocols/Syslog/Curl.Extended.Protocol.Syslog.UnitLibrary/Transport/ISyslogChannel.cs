namespace Curl.Extended.Protocol.Syslog.Transport;

/// <summary>An open way to a collector. Disposing it closes it.</summary>
internal interface ISyslogChannel : IAsyncDisposable
{
    /// <summary>Sends one message, framed as the carrier frames it.</summary>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns>The bytes sent: the message in the carrier's framing.</returns>
    /// <exception cref="Message.SyslogException">The send failed (exit 55).</exception>
    ValueTask<byte[]> SendAsync(byte[] message, CancellationToken cancellationToken);

    /// <summary>Says that the last message has been sent.</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>A task that ends when the carrier's sending side is closed.</returns>
    /// <exception cref="Message.SyslogException">The close failed (exit 55).</exception>
    ValueTask CompleteAsync(CancellationToken cancellationToken);
}
