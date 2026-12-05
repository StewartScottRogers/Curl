using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins what <see cref="TcpConnector" /> does with a CONNECT reply holding a header line with no colon
/// (STD-260, measured with curl 8.23.0): a target that <see cref="ConnectTarget.SpeaksHttp" /> fails with exit 43 and
/// reports the status and the head before the line; any other keeps the tunnel and counts the whole head.
/// </summary>
public sealed partial class TcpConnectorTests
{
    private const string ReplyWithColonlessHeaderLine = "HTTP/1.1 200 OK\r\nbad header\r\n\r\n";

    [TestMethod]
    public async Task ConnectAsync_WhenAnHttpTransfersConnectReplyHoldsALineWithoutColon_FailsWithExit43AfterTheHeadBeforeIt()
    {
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(ReplyWithColonlessHeaderLine));
        var connector = CreateProxyConnector(proxyConnection, new FakeTlsProvider());

        var result = await ConnectLoggedAsync(connector, PlainTarget with { SpeaksHttp = true });

        Diagnostics.Assert("exit code", CurlExitCode.BadFunctionArgument, result.ExitCode);
        Assert.AreEqual(CurlExitCode.BadFunctionArgument, result.ExitCode);
        Assert.AreEqual("Invalid response header", result.ErrorMessage);
        Assert.AreEqual(200, result.ProxyConnectResponseCode);
        Assert.AreEqual(17L, result.ProxyConnectHeaderBytes);
        Assert.IsNull(result.Connection);
    }

    [TestMethod]
    public async Task ConnectAsync_WhenANonHttpTransfersConnectReplyHoldsALineWithoutColon_KeepsTheTunnelAndCountsTheWholeHead()
    {
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(ReplyWithColonlessHeaderLine));
        var connector = CreateProxyConnector(proxyConnection, new FakeTlsProvider());

        var result = await ConnectLoggedAsync(connector, PlainTarget);

        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(200, result.ProxyConnectResponseCode);
        Assert.AreEqual((long)ReplyWithColonlessHeaderLine.Length, result.ProxyConnectHeaderBytes);
    }
}
