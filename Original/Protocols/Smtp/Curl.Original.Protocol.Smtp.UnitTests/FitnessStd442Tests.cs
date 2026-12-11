using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// STD-442 (BL-6709): over STARTTLS curl 8.23.0's Schannel build writes a certificate failure once under <c>-v</c>; the TLS
/// provider already wrote it, so the handler leaves its own echo out when the failure says it was echoed.
/// </summary>
[TestClass]
public sealed class FitnessStd442Tests
{
    private const string Message = "schannel: the certificate or certificate chain is based on an untrusted root";

    [TestMethod]
    public async Task ExecuteAsync_StartTlsFailureTheProviderEchoed_IsWrittenOnce()
    {
        var events = await RunAsync(ConnectResult.Failed(CurlExitCode.PeerFailedVerification, Message).WithErrorMessageEchoed());

        Assert.IsFalse(events.Info.Contains(Message));
    }

    [TestMethod]
    public async Task ExecuteAsync_StartTlsFailureTheProviderDidNotEcho_IsWrittenByTheHandler()
    {
        var events = await RunAsync(ConnectResult.Failed(CurlExitCode.PeerFailedVerification, Message));

        Assert.AreEqual(1, events.Info.Count(line => line == Message));
    }

    private static async Task<RecordingTransferEvents> RunAsync(ConnectResult handshake)
    {
        var events = new RecordingTransferEvents();
        var context = new TransferContext { Url = CurlUrl.Parse("smtp://127.0.0.1:18025/client.example"), Output = Stream.Null, SslLevel = TransportSecurityLevel.Required, Events = events };
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes("220 localhost ESMTP\r\n250-localhost\r\n250 STARTTLS\r\n220 Ready to start TLS\r\n"));

        var run = await SmtpRun.ExecuteAsync(context, connection, handshake);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, run.Result.ExitCode);
        Assert.AreEqual(handshake.IsErrorMessageEchoed, run.Result.IsErrorMessageEchoed);
        return events;
    }
}
