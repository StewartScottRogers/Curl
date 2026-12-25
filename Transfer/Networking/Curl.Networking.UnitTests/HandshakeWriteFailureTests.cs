using System.Net.Sockets;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Pins BL-7357: a TLS handshake whose write the connection fails is curl 8.24.0's <c>Send failure</c>, exit 35, where a failed
/// read is <c>Recv failure</c>.
/// </summary>
[TestClass]
public sealed class HandshakeWriteFailureTests
{
    private const string Host = "localhost";

    [TestMethod]
    [DataRow(true, SocketError.ConnectionReset, "Send failure: Connection was reset")]
    [DataRow(true, SocketError.ConnectionAborted, "Send failure: Connection was aborted")]
    [DataRow(false, SocketError.ConnectionReset, "Send failure: Connection reset by peer")]
    public async Task AuthenticateAsClientAsync_OfSslStreamWhenAWriteFails_IsTheSendFailure(bool matchesSchannelBuild, SocketError error, string expected)
    {
        SslStreamTlsProvider provider = new(new TlsClientOptions(Insecure: true), matchesSchannelBuild);

        ConnectResult result = await provider.AuthenticateAsClientAsync(new ResettingConnection(error, failsWrites: true), Host, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(expected, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(true, SocketError.ConnectionReset, "Send failure: Connection was reset")]
    [DataRow(false, SocketError.ConnectionReset, "Send failure: Connection reset by peer")]
    public async Task AuthenticateAsClientAsync_OfTheHandBuiltClientWhenAWriteFails_IsTheSendFailure(bool matchesSchannelBuild, SocketError error, string expected)
    {
        HandBuiltTlsProvider provider = new(
            new TlsClientOptions(Insecure: true), matchesSchannelBuild, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance);

        ConnectResult result = await provider.AuthenticateAsClientAsync(new ResettingConnection(error, failsWrites: true), Host, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(expected, result.ErrorMessage);
    }
}
