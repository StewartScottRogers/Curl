using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// STD-442 (BL-6709): over STARTTLS curl 8.23.0's Schannel build writes a certificate failure once under <c>-v</c>; the TLS
/// provider already wrote it, so the handler leaves its own echo out when the failure says it was echoed.
/// </summary>
[TestClass]
public sealed class FitnessStd442Tests
{
    private const string Greeting = "* OK [CAPABILITY IMAP4rev1 STARTTLS AUTH=PLAIN] ready\r\n";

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
        var context = new TransferContext { Url = CurlUrl.Parse("imap://127.0.0.1:18143/"), Output = Stream.Null, SslLevel = TransportSecurityLevel.Required, Events = events };
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(Greeting + "* CAPABILITY IMAP4rev1 STARTTLS\r\nA001 OK done\r\n"), Encoding.Latin1.GetBytes("A002 OK go\r\n"));

        var run = await ImapRun.ExecuteAsync(context, connection, handshake);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, run.Result.ExitCode);
        Assert.AreEqual(handshake.IsErrorMessageEchoed, run.Result.IsErrorMessageEchoed);
        return events;
    }
}
