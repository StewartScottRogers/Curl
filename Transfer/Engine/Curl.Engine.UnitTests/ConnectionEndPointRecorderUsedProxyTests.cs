using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Engine;

/// <summary>
/// Pins BL-7050: a transfer whose connect goes through a proxy reports <see cref="TransferReport.UsedProxy" />
/// whatever its handler says, as curl 8.24.0 prints <c>%{proxy_used}</c> 1 for every scheme, also when the
/// proxy could not be reached, <c>tftp</c> included (BL-7534); a direct transfer's result is left as it was.
/// </summary>
[TestClass]
public sealed class ConnectionEndPointRecorderUsedProxyTests
{
    private static readonly ProxyEndpoint Proxy = new(ProxyKind.Http, "proxy", 3128, null);

    private static readonly ConnectTarget Direct = new("h", 2628, false);

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("tunnelled")]
    [DataRow("forwarded")]
    [DataRow("asked for a UDP tunnel")]
    public async Task ConnectAsync_ThroughAProxyThatFails_ReportsThatAProxyWasUsed(string how)
    {
        ConnectionEndPointRecorder recorder = new();
        EndPointRecordingConnector connector = Recording(recorder);
        ConnectTarget target = how switch
        {
            "tunnelled" => Direct with { Proxy = Proxy },
            "forwarded" => Direct with { ForwardProxy = Proxy },
            _ => Direct with { IsForwardProxy = true },
        };
        Diagnostics.Arrange("proxy", how);

        await connector.ConnectAsync(target, CancellationToken.None);
        TransferReport report = recorder.ReportOn(TransferResult.Success(3)).Report!;
        Diagnostics.Act("report", report);

        Diagnostics.Assert("used proxy", true, report.UsedProxy);
        Assert.IsTrue(report.UsedProxy);
        Assert.AreEqual(3, report.DownloadSize);
    }

    [TestMethod]
    public async Task ConnectAsync_Direct_LeavesTheResultAsItWas()
    {
        ConnectionEndPointRecorder recorder = new();
        TransferResult result = TransferResult.Success(0);

        await Recording(recorder).ConnectAsync(Direct, CancellationToken.None);
        TransferResult reported = recorder.ReportOn(result);
        Diagnostics.Act("result returned unchanged", ReferenceEquals(result, reported));

        Diagnostics.Assert("result returned unchanged", true, ReferenceEquals(result, reported));
        Assert.AreSame(result, reported);
    }

    [TestMethod]
    public async Task ReportOn_AHandlerThatAlreadySaysAProxyWasUsed_LeavesItsReport()
    {
        ConnectionEndPointRecorder recorder = new();
        TransferResult result = TransferResult.Success(0) with { Report = new TransferReport { UsedProxy = true } };

        await Recording(recorder).ConnectAsync(Direct with { Proxy = Proxy }, CancellationToken.None);
        TransferResult reported = recorder.ReportOn(result, handlerCountsConnections: true);
        Diagnostics.Act("result returned unchanged", ReferenceEquals(result, reported));

        Diagnostics.Assert("result returned unchanged", true, ReferenceEquals(result, reported));
        Assert.AreSame(result, reported);
    }

    [TestMethod]
    public async Task Clear_AfterATransferThroughAProxy_ForgetsIt()
    {
        ConnectionEndPointRecorder recorder = new();
        await Recording(recorder).ConnectAsync(Direct with { Proxy = Proxy }, CancellationToken.None);
        TransferResult result = TransferResult.Success(0);

        recorder.Clear();
        TransferResult reported = recorder.ReportOn(result);
        Diagnostics.Act("result returned unchanged", ReferenceEquals(result, reported));

        Diagnostics.Assert("result returned unchanged", true, ReferenceEquals(result, reported));
        Assert.AreSame(result, reported);
    }

    [TestMethod]
    [DataRow("QUIC")]
    [DataRow("QUIC session")]
    [DataRow("CONNECT-UDP")]
    public async Task OtherConnects_ThroughAProxy_ReportThatAProxyWasUsed(string kind)
    {
        ConnectionEndPointRecorder recorder = new();
        EndPointRecordingConnector connector = new(
            new ScriptedQuicConnector(
                MultiplexedConnectResult.Failed(CurlExitCode.CouldntConnect, "no QUIC"),
                new RecordingConnector(CurlExitCode.CouldntConnect, "unused")),
            recorder);
        ConnectTarget target = Direct with { Proxy = Proxy };
        Diagnostics.Arrange("connect", kind);

        switch (kind)
        {
            case "QUIC":
                await connector.ConnectMultiplexedAsync(target, CancellationToken.None);
                break;
            case "QUIC session":
                await connector.ConnectMultiplexedSessionAsync(target, _ => throw new InvalidOperationException("no session"), CancellationToken.None);
                break;
            default:
                await connector.OpenUdpTunnelAsync(target, CancellationToken.None);
                break;
        }

        TransferReport report = recorder.ReportOn(TransferResult.Success(0)).Report!;
        Diagnostics.Act("report", report);

        Diagnostics.Assert("used proxy", true, report.UsedProxy);
        Assert.IsTrue(report.UsedProxy);
    }

    private static EndPointRecordingConnector Recording(ConnectionEndPointRecorder recorder) =>
        new(new RecordingConnector(CurlExitCode.CouldntConnect, "Failed to connect"), recorder);
}
