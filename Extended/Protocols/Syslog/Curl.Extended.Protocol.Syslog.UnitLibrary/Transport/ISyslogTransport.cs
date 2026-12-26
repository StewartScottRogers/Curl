using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.Transport;

/// <summary>A carrier of syslog messages: opens the channel one transfer sends them over.</summary>
internal interface ISyslogTransport
{
    /// <summary>Opens a channel to a collector.</summary>
    /// <param name="host">The collector's host.</param>
    /// <param name="port">The collector's port.</param>
    /// <param name="context">The transfer.</param>
    /// <returns>The channel.</returns>
    /// <exception cref="Message.SyslogException">The collector cannot be reached, with the exit code saying why.</exception>
    ValueTask<ISyslogChannel> OpenAsync(string host, int port, ITransferContext context);
}
