using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins what an <c>ftp -p</c> transfer reports once its HTTP proxy answered the data connection's CONNECT (BL-7599),
/// measured with curl 8.24.0 on Windows through a loopback proxy: <c>%{http_code}</c> is 000 when the tunnel does not
/// open, and a reply that ended drops the control connection's lines with a colon from <c>%{num_headers}</c>.
/// </summary>
[TestClass]
public sealed class FtpProtocolHandlerProxyDataRefusalReportTests
{
    private const string Login =
        "220 hi\r\n331 pw\r\n230 Logged in: yes\r\n257 \"/\"\r\n227 Entering Passive Mode (127,0,0,1,7,208)\r\n";

    [TestMethod]
    [DataRow(ProxyKind.Http, CurlExitCode.CouldntConnect, 403, 0, 0, DisplayName = "a refusal")]
    [DataRow(ProxyKind.Https, CurlExitCode.HttpReturnedError, 403, 0, 0, DisplayName = "a refusal under -f")]
    [DataRow(ProxyKind.Http, CurlExitCode.RecvError, 403, 0, 1, DisplayName = "a reply cut short")]
    [DataRow(ProxyKind.Http10, CurlExitCode.RecvError, 0, 0, 1, DisplayName = "no reply")]
    [DataRow(ProxyKind.Socks5, CurlExitCode.CouldntConnect, 0, 227, 1, DisplayName = "a SOCKS proxy")]
    public async Task ExecuteAsync_DataConnectFailsThroughAProxy_ReportsAsCurlDoes(
        ProxyKind kind, CurlExitCode exitCode, int status, int responseCode, int headers)
    {
        var connector = new QueuedConnector(
            ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(Login))),
            ConnectResult.Failed(exitCode, "failed", null, 0, status));

        TransferResult result = await new FtpProtocolHandler(connector).ExecuteAsync(ContextThrough(kind));

        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(responseCode, result.Report!.ResponseCode);
        Assert.HasCount(headers, result.Report.PseudoHeaders);
    }

    [TestMethod]
    public async Task ExecuteAsync_DataTunnelOpensAndTheDownloadSucceeds_DropsTheControlLinesWithAColon()
    {
        var connector = new QueuedConnector(
            ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(Login + "200 ok\r\n213 2\r\n150 go\r\n226 done\r\n221 bye\r\n"))),
            ConnectResult.Connected(new ScriptedConnection("hi"u8.ToArray())));

        TransferResult result = await new FtpProtocolHandler(connector).ExecuteAsync(ContextThrough(ProxyKind.Http));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(226, result.Report!.ResponseCode);
        Assert.IsEmpty(result.Report.PseudoHeaders);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectTimeoutEndsTheDataConnectThroughAProxy_ReportsNoResponseCode()
    {
        SteppingTimeProvider clock = new();
        var connector = new StallingDataConnector(ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(Login))), () => clock.Advance(TimeSpan.FromSeconds(1)));
        TransferContext context = ContextThrough(ProxyKind.Http, clock);

        TransferResult result = await new FtpProtocolHandler(connector).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(0, result.Report!.ResponseCode);
        Assert.HasCount(1, result.Report.PseudoHeaders);
    }

    // -m cancels the transfer's own token; the report travels on the cancellation (BL-7634, measured with a 200 and a
    // 403 reply that stall).
    [TestMethod]
    [DataRow(ProxyKind.Http, 0, DisplayName = "an HTTP proxy")]
    [DataRow(ProxyKind.Https, 0, DisplayName = "an HTTPS proxy")]
    [DataRow(ProxyKind.Socks5, 227, DisplayName = "a SOCKS proxy")]
    public async Task ExecuteAsync_MaxTimeEndsTheDataConnectThroughAProxy_ReportsAsCurlDoes(ProxyKind kind, int responseCode)
    {
        using CancellationTokenSource maxTime = new();
        var connector = new StallingDataConnector(ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(Login))), maxTime.Cancel);
        TransferContext context = ContextThrough(kind, cancellationToken: maxTime.Token);

        OperationCanceledException cancelled = await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await new FtpProtocolHandler(connector).ExecuteAsync(context));

        var report = (TransferReport)cancelled.Data["Curl.Engine.TransferReport"]!;
        Assert.AreEqual(responseCode, report.ResponseCode);
    }

    private static TransferContext ContextThrough(ProxyKind kind, TimeProvider? clock = null, CancellationToken cancellationToken = default) =>
        new()
        {
            Url = CurlUrl.Parse("ftp://example.test/x"),
            Output = new MemoryStream(),
            Proxy = new ProxyEndpoint(kind, "proxy.test", 3128, null),
            FtpDisableEpsv = true,
            ConnectTimeout = TimeSpan.FromSeconds(1),
            TimeProvider = clock ?? TimeProvider.System,
            CancellationToken = cancellationToken,
        };

    /// <summary>Gives the control connection, then lets the data connect's time pass and waits to be cancelled.</summary>
    private sealed class StallingDataConnector(ConnectResult control, Action passTime) : IConnector
    {
        private int connects;

        public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            if (++connects == 1)
            {
                return control;
            }

            passTime();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("An infinite delay ended without being cancelled.");
        }
    }
}
