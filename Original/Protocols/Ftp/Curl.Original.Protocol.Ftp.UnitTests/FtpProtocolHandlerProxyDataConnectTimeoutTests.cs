using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins what an <c>ftp -p</c> transfer says when <c>--connect-timeout</c> passes while its HTTP proxy's reply to the data
/// connection's CONNECT is awaited, measured with curl 8.24.0 on Windows through a loopback proxy (BL-7635).
/// </summary>
[TestClass]
public sealed class FtpProtocolHandlerProxyDataConnectTimeoutTests
{
    private const string Login = "220 hi\r\n331 pw\r\n230 ok\r\n257 \"/\"\r\n";

    [TestMethod]
    public async Task ExecuteAsync_EpsvDataConnectStalls_SendsPasvAndSaysServerResponseTimeout()
    {
        (TransferResult result, string[] info, string sent) = await RunAsync(Login + "229 ok (|||2000|)\r\n", disableEpsv: false);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("server response timeout", result.ErrorMessage);
        Assert.AreEqual(0, result.Report!.ResponseCode);
        CollectionAssert.AreEqual(
            new[] { "Proxy CONNECT aborted due to timeout", "Failed EPSV attempt. Disabling EPSV", "server response timeout", "shutting down connection #0" },
            info);
        Assert.EndsWith("EPSV\r\nPASV\r\n", sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_PasvDataConnectStalls_SaysProxyConnectAborted()
    {
        (TransferResult result, string[] info, string sent) = await RunAsync(Login + "227 ok (127,0,0,1,7,208)\r\n", disableEpsv: true);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Proxy CONNECT aborted due to timeout", result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { "Proxy CONNECT aborted due to timeout", "shutting down connection #0" }, info);
        Assert.EndsWith("PASV\r\n", sent);
    }

    private static async Task<(TransferResult Result, string[] Info, string Sent)> RunAsync(string replies, bool disableEpsv)
    {
        SteppingTimeProvider clock = new();
        RecordingTransferEvents events = new();
        ScriptedConnection control = new(Encoding.Latin1.GetBytes(replies));
        var connector = new ConnectStallingConnector(ConnectResult.Connected(control), () => clock.Advance(TimeSpan.FromSeconds(1)));
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("ftp://example.test/x"),
            Output = new MemoryStream(),
            Proxy = new ProxyEndpoint(ProxyKind.Http, "proxy.test", 3128, null),
            FtpDisableEpsv = disableEpsv,
            ConnectTimeout = TimeSpan.FromSeconds(1),
            TimeProvider = clock,
            Events = events,
        };

        TransferResult result = await new FtpProtocolHandler(connector).ExecuteAsync(context);

        string[] info = [.. events.Info.SkipWhile(line => line != "Proxy CONNECT aborted due to timeout")];
        return (result, info, Encoding.Latin1.GetString(control.Sent));
    }

    /// <summary>Gives the control connection, then sends the data connection's CONNECT and waits to be cancelled.</summary>
    private sealed class ConnectStallingConnector(ConnectResult control, Action passTime) : IConnector
    {
        private int connects;

        public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            if (++connects == 1)
            {
                return control;
            }

            target.Events.ReportRequestHeader("CONNECT example.test:2000 HTTP/1.1\r\n\r\n"u8);
            passTime();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("An infinite delay ended without being cancelled.");
        }
    }
}
