using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins BL-7509: the data connection's connect is told the <c>Proxy-Authorization</c> the control connection's tunnel was
/// opened with, so its first CONNECT carries it.
/// </summary>
[TestClass]
public sealed class FtpDataProxyAuthorizationTests
{
    [TestMethod]
    [DataRow("Basic YTpi")]
    [DataRow(null)]
    public async Task ExecuteAsync_ControlTunnelOpened_HandsItsProxyAuthorizationToTheDataConnect(string? sent)
    {
        var control = new ScriptedConnection(Encoding.Latin1.GetBytes("220 ready\r\n331 pass\r\n230 in\r\n257 \"/\"\r\n229 go (|||50000|)\r\n200 ok\r\n213 3\r\n150 opening\r\n226 done\r\n"));
        var connector = new QueuedConnector(
            ConnectResult.Connected(control).WithProxyAuthorizationSent(sent),
            ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes("abc"))));

        TransferResult result = await new FtpProtocolHandler(connector, new QueuedListener(), new QueuedTlsProvider())
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("ftp://127.0.0.1:18437/f"), Output = new MemoryStream() });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsNull(connector.Targets[0].ProxyAuthorizationKept);
        Assert.AreEqual(sent, connector.Targets[1].ProxyAuthorizationKept);
    }
}
