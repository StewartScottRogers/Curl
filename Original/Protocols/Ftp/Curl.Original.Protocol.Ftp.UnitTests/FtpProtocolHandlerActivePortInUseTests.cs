using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins what <c>--ftp-port</c> does with its port after <c>EPRT</c> is refused (STD-299, BL-6405).
/// Measured with curl 8.23.0 against a control-channel stand-in that answers <c>EPRT</c> and
/// <c>PORT</c> with <c>500</c>: <c>--ftp-port 127.0.0.1:39621</c> sent <c>EPRT |1|127.0.0.1|39621|</c>,
/// printed <c>* disabling EPRT usage</c> and <c>* bind() failed, ran out of ports</c>, ended
/// <c>curl: (30) bind() failed, ran out of ports</c> and sent no <c>PORT</c>; the range
/// <c>127.0.0.1:39622-39625</c> sent <c>EPRT |1|127.0.0.1|39622|</c> and then
/// <c>PORT 127,0,0,1,154,199</c> (port 39623), because curl closes the <c>EPRT</c> listener only
/// after the new bind.
/// </summary>
[TestClass]
public sealed class FtpProtocolHandlerActivePortInUseTests
{
    private const string Url = "ftp://127.0.0.1:18437";

    private const string LoggedIn = "220 Recorder ready\r\n331 Password required\r\n230 Logged in\r\n257 \"/\" is current directory\r\n";

    private const string LogInSent = "USER anonymous\r\nPASS ftp@example.com\r\nPWD\r\n";

    [TestMethod]
    public async Task ExecuteAsync_FixedPortAndEprtRefused_FailsToBindAgainAndSendsNoPort()
    {
        PortInUseListener listener = new();

        (TransferResult result, string sent) = await RunAsync("127.0.0.1:39621", LoggedIn + "500 Illegal EPRT command\r\n221 Bye\r\n", listener);

        Assert.AreEqual(LogInSent + "EPRT |1|127.0.0.1|39621|\r\nQUIT\r\n", sent);
        Assert.AreEqual(CurlExitCode.FtpPortFailed, result.ExitCode);
        Assert.AreEqual("bind() failed, ran out of ports", result.ErrorMessage);
        Assert.AreEqual(2, listener.Targets.Count);
        Assert.IsTrue(listener.Bound[0].IsDisposed);
    }

    [TestMethod]
    public async Task ExecuteAsync_PortRangeAndEprtRefused_SendsPortWithTheNextPort()
    {
        PortInUseListener listener = new();

        (TransferResult result, string sent) = await RunAsync("127.0.0.1:39622-39625", LoggedIn + "500 Illegal EPRT command\r\n500 Illegal PORT command\r\n221 Bye\r\n", listener);

        Assert.AreEqual(LogInSent + "EPRT |1|127.0.0.1|39622|\r\nPORT 127,0,0,1,154,199\r\nQUIT\r\n", sent);
        Assert.AreEqual(CurlExitCode.FtpPortFailed, result.ExitCode);
        Assert.AreEqual("Failed to do PORT", result.ErrorMessage);
        Assert.IsTrue(listener.Bound[0].IsDisposed);
        Assert.AreEqual(2, listener.Bound.Count);
    }

    private static async Task<(TransferResult Result, string Sent)> RunAsync(string ftpPort, string replies, PortInUseListener listener)
    {
        var control = new ScriptedConnection(Encoding.Latin1.GetBytes(replies)) { LocalEndPoint = new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 55129) };
        var context = MutableContext.Build(
            new TransferContext { Url = CurlUrl.Parse(Url + "/a.txt"), Output = new MemoryStream() },
            mutable => mutable.FtpPort = ftpPort);
        var handler = new FtpProtocolHandler(new QueuedConnector(ConnectResult.Connected(control)), listener, new QueuedTlsProvider());

        TransferResult result = await handler.ExecuteAsync(context);

        return (result, Encoding.Latin1.GetString(control.Sent));
    }
}
