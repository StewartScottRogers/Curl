using System.Text;
using Curl.Original.Protocol.Pop3.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// STD-442 (BL-6709): over STLS curl 8.23.0's Schannel build writes a certificate failure once under <c>-v</c>; the TLS
/// provider already wrote it, so the handler leaves its own echo out when the failure says it was echoed.
/// </summary>
[TestClass]
public sealed class FitnessStd442Tests
{
    private const string Message = "schannel: the certificate or certificate chain is based on an untrusted root";

    [TestMethod]
    public async Task ExecuteAsync_StlsFailureTheProviderEchoed_IsWrittenOnce()
    {
        var events = await RunAsync(ConnectResult.Failed(CurlExitCode.PeerFailedVerification, Message).WithErrorMessageEchoed());

        Assert.IsFalse(events.Info.Contains(Message));
    }

    [TestMethod]
    public async Task ExecuteAsync_StlsFailureTheProviderDidNotEcho_IsWrittenByTheHandler()
    {
        var events = await RunAsync(ConnectResult.Failed(CurlExitCode.PeerFailedVerification, Message));

        Assert.AreEqual(1, events.Info.Count(line => line == Message));
    }

    private static async Task<RecordingTransferEvents> RunAsync(ConnectResult handshake)
    {
        var events = new RecordingTransferEvents();
        var context = new TransferContext { Url = CurlUrl.Parse("pop3://127.0.0.1:18110/"), Output = Stream.Null, SslLevel = TransportSecurityLevel.Required, Events = events };
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes("+OK POP3 ready\r\n+OK Capability list follows\r\nUSER\r\nSTLS\r\n.\r\n+OK Begin TLS negotiation\r\n"));
        var result = await new Pop3ProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider(handshake)).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.AreEqual(handshake.IsErrorMessageEchoed, result.IsErrorMessageEchoed);
        return events;
    }
}
