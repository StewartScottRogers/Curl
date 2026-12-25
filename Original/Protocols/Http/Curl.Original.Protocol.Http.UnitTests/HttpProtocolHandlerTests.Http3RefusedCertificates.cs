using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// The certificates <c>%{certs}</c> lists when both attempts of an <c>--http3</c> race fail: the ones the QUIC attempt refused once its
/// handshake was over, as curl 8.24.0 lists them (measured on Windows and Linux, BL-7102); without any, the TCP attempt's.
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    [DataRow(true, true, (byte)1, DisplayName = "both list some: the QUIC attempt's")]
    [DataRow(true, false, (byte)1, DisplayName = "the QUIC attempt alone")]
    [DataRow(false, true, (byte)2, DisplayName = "the TCP attempt alone")]
    public async Task ExecuteAsync_Http3BothFail_ListsTheRefusedCertificates(bool quicLists, bool tcpLists, byte expected)
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RacingConnector connector = new();
        IReadOnlyList<ReadOnlyMemory<byte>> none = [];
        connector.TcpResult.SetResult(ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "tcp").WithPeerCertificates(tcpLists ? [new byte[] { 2 }] : none));

        Task<TransferResult> transfer = RaceHandler(connector).ExecuteAsync(RaceContext(time)).AsTask();
        await connector.QuicStarted;
        connector.QuicResult.SetResult(MultiplexedConnectResult.Failed(CurlExitCode.PeerFailedVerification, "quic").WithPeerCertificates(quicLists ? [new byte[] { 1 }] : none));
        TransferResult result = await transfer;

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.AreEqual("tcp", result.ErrorMessage, "QUIC had failed before TCP started.");
        Assert.AreEqual(expected, result.Report!.PeerCertificates.Single().Span[0]);
    }
}
