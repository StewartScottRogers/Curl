using System.Net.Sockets;
using Curl.Extended.Protocol.Syslog.Message;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.Transport;

/// <summary>How a transfer ends when a message cannot be sent: exit 55, in curl's words and never .NET's.</summary>
internal static class SyslogSendFailure
{
    private const string NoWords = "Failed sending data to the peer";

    /// <summary>Gives the failure of a send over a stream connection.</summary>
    /// <param name="failure">The failed write.</param>
    /// <returns>The failure to throw.</returns>
    public static SyslogException Of(IOException failure) =>
        new(CurlExitCode.SendError, CurlSocketErrorText.SendFailure(failure) ?? NoWords);

    /// <summary>Gives the failure of a datagram's send, such as one too large for a datagram.</summary>
    /// <param name="failure">The failed send.</param>
    /// <returns>The failure to throw.</returns>
    public static SyslogException Of(SocketException failure) =>
        new(CurlExitCode.SendError, $"Send failure: {CurlSocketErrorText.Words(failure, OperatingSystem.IsWindows())}");
}
