using System.Diagnostics.CodeAnalysis;
using System.Net.Sockets;
using Curl.Kerberos;

namespace Curl.Engine;

/// <summary>
/// Connects the hand-built Kerberos route to the KCM credential cache daemon over its Unix
/// domain socket, as MIT's <c>cc_kcm.c</c> does, so a <c>KCM:</c> cache is read and written
/// (BL-6550). A socket nothing listens on, or one that cannot be named, is no daemon.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin Unix socket adapter; every line needs a live KCM daemon.")]
internal sealed class UnixSocketKerberosKcmConnector : IKerberosKcmConnector
{
    /// <inheritdoc />
    public Stream? Connect(string socketPath)
    {
        Socket? socket = null;
        try
        {
            socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            socket.Connect(new UnixDomainSocketEndPoint(socketPath));
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch (Exception exception) when (exception is SocketException or ArgumentException or PlatformNotSupportedException)
        {
            socket?.Dispose();
            return null;
        }
    }
}
