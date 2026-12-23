using System.Net;
using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins ADR-1829 (BL-7240): a listener no server could connect back to, as under <c>--ssh-jump</c>, ends <c>-P</c> with its
/// refusal before an address is looked up, a port is bound, or <c>EPRT</c> or <c>PORT</c> names one to the server.
/// </summary>
[TestClass]
public sealed class FtpActiveModeRefusedListenerTests
{
    private const string Refusal = "--ssh-jump cannot be used with --ftp-port (-P)";

    [TestMethod]
    [DataRow("-", true)]
    [DataRow("127.0.0.1", true)]
    [DataRow("127.0.0.1", false)]
    [DataRow("unresolvable.example", true)]
    public async Task ExecuteAsync_TheListenerRefusesBeforeListening_FailsWithItsMessageAndAnnouncesNothing(string ftpPort, bool useEprt)
    {
        var control = new ScriptedConnection(Encoding.Latin1.GetBytes("220 ready\r\n331 password\r\n230 in\r\n257 \"/\" is current\r\n200 OK\r\n"))
        {
            LocalEndPoint = new IPEndPoint(IPAddress.Loopback, 50000),
        };
        var listener = new RefusingListener();
        var context = MutableContext.Build(
            new TransferContext { Url = CurlUrl.Parse("ftp://127.0.0.1/a.txt"), Output = new MemoryStream() },
            mutable =>
            {
                mutable.FtpPort = ftpPort;
                mutable.FtpUseEprt = useEprt;
            });

        TransferResult result = await new FtpProtocolHandler(new QueuedConnector(ConnectResult.Connected(control)), listener, new QueuedTlsProvider()).ExecuteAsync(context);

        string sent = Encoding.Latin1.GetString(control.Sent);
        Assert.AreEqual(CurlExitCode.FtpPortFailed, result.ExitCode);
        Assert.AreEqual(Refusal, result.ErrorMessage);
        Assert.DoesNotContain("EPRT", sent);
        Assert.DoesNotContain("PORT", sent);
        Assert.AreEqual(0, listener.Asked);
    }

    private sealed class RefusingListener : IConnectionListener
    {
        public int Asked { get; private set; }

        public ListenResult? RefusalBeforeListening { get; } = ListenResult.Failed(CurlExitCode.FtpPortFailed, Refusal);

        public ValueTask<ListenResult> ListenAsync(ListenTarget target, CancellationToken cancellationToken)
        {
            Asked++;
            return ValueTask.FromResult(RefusalBeforeListening!);
        }
    }
}
