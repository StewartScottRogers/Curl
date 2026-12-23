using System.Text;
using Curl.Core;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Engine;

/// <summary>
/// Pins which connector an FTP transfer's passive data connection opens through (ADR-1815, BL-7160): an extension's when it
/// replaces curl's, so a tunnel carries the data as it carries the control connection, and curl's FTP data connector otherwise.
/// </summary>
public sealed partial class EngineCompositionTests
{
    [TestMethod]
    [DataRow(true, DisplayName = "an extension's connector")]
    [DataRow(false, DisplayName = "an extension that keeps curl's connector")]
    public async Task CreateProtocolHandlers_WithAnExtensionConnector_OpensFtpDataThroughTheConnectorTheControlConnectionUses(bool isReplaced)
    {
        FtpControlConnector control = new();
        RecordingConnector curlsData = new(CurlExitCode.CouldntConnect, ConnectFailure);
        ProtocolDispatcher dispatcher = new(EngineComposition.CreateProtocolHandlers(
            isReplaced ? new RecordingConnector(CurlExitCode.CouldntConnect, ConnectFailure) : control,
            new RecordingDatagramConnector(CurlExitCode.CouldntConnect, ConnectFailure),
            new PassThroughTlsProvider(),
            new LoopbackDnsResolver(),
            ftpDataConnector: curlsData,
            extensionConnector: connector => isReplaced ? control : connector));

        _ = await dispatcher.DispatchAsync(new TransferContext { Url = CurlUrl.Parse("ftp://192.0.2.1/file"), Output = new MemoryStream() });
        Diagnostics.Act("control and data ports", string.Join(",", control.Ports));

        Assert.AreEqual(isReplaced ? 0 : 2, curlsData.Targets.Count, "EPSV's and then PASV's data connection");
        CollectionAssert.AreEqual(isReplaced ? new[] { 21, 40000, 40000 } : [21], control.Ports);
    }

    // ADR-1829 (BL-7240): beside a tunnel the host puts a refusing listener over curl's.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task CreateProtocolHandlers_WithAnExtensionFtpListener_GivesItFtpsActiveModeInPlaceOfCurls(bool isReplaced)
    {
        RecordingConnectionListener curls = new();
        RecordingConnectionListener extensions = new();
        ProtocolDispatcher dispatcher = new(EngineComposition.CreateProtocolHandlers(
            new FtpControlConnector(),
            new RecordingDatagramConnector(CurlExitCode.CouldntConnect, ConnectFailure),
            new PassThroughTlsProvider(),
            new LoopbackDnsResolver(),
            ftpListener: curls,
            extensionFtpListener: isReplaced ? _ => extensions : null));

        TransferResult result = await dispatcher.DispatchAsync(new TransferContext { Url = CurlUrl.Parse("ftp://192.0.2.1/file"), Output = new MemoryStream(), FtpPort = "127.0.0.1" });
        Diagnostics.Act("result", result);

        Assert.AreEqual(CurlExitCode.FtpPortFailed, result.ExitCode);
        Assert.HasCount(1, (isReplaced ? extensions : curls).Targets);
        Assert.IsEmpty((isReplaced ? curls : extensions).Targets);
    }

    /// <summary>Answers the first connect with an FTP control connection whose <c>EPSV</c> and <c>PASV</c> replies name port 40000, and refuses the rest.</summary>
    private sealed class FtpControlConnector : IConnector
    {
        private readonly ScriptedConnector first = new([Encoding.ASCII.GetBytes("220 ready\r\n331 password\r\n230 in\r\n257 \"/\"\r\n229 Entering Extended Passive Mode (|||40000|)\r\n227 Entering Passive Mode (192,0,2,1,156,64)\r\n")]);

        public List<int> Ports { get; } = [];

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Ports.Add(target.Port);
            return Ports.Count == 1
                ? first.ConnectAsync(target, cancellationToken)
                : ValueTask.FromResult(ConnectResult.Failed(CurlExitCode.CouldntConnect, ConnectFailure));
        }
    }
}
