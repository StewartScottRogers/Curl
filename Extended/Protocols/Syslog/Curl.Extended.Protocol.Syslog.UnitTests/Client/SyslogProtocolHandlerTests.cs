using System.Net;
using System.Net.Sockets;
using System.Text;
using Curl.Extended.Protocol.Syslog.Client;
using Curl.Extended.Protocol.Syslog.Transport;
using Curl.Extended.Protocol.Syslog.UnitTests.Transport;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.UnitTests.Client;

[TestClass]
public sealed class SyslogProtocolHandlerTests
{
    private const string Url = "syslog://collector/?host=web1&time=2026-12-25T10:00:00Z";
    private const string Hello = "<13>1 2026-12-25T10:00:00Z web1 curl - - - hello";

    private static TransferContext Context(string url = Url, string? data = "hello", string? upload = null, Stream? output = null) =>
        new()
        {
            Url = CurlUrl.Parse(url),
            Output = output ?? new MemoryStream(),
            PostData = data is null ? default(ReadOnlyMemory<byte>?) : Encoding.UTF8.GetBytes(data),
            Upload = upload is null ? null : new MemoryStream(Encoding.UTF8.GetBytes(upload)),
        };

    private static ProtocolHandlerServices Services(FakeSyslogNetwork network) => new(network, network, null!, null!);

    private static ValueTask<TransferResult> ExecuteAsync(FakeSyslogNetwork network, ITransferContext context) =>
        new SyslogProtocolHandler(Services(network), () => "box").ExecuteAsync(context);

    private static async Task<TransferResult> AssertFailsAsync(CurlExitCode expected, FakeSyslogNetwork network, ITransferContext context)
    {
        TransferResult result = await ExecuteAsync(network, context);

        Assert.AreEqual(expected, result.ExitCode, result.ErrorMessage);
        return result;
    }

    [TestMethod]
    public async Task ExecuteAsync_DataOverUdp_SendsOneDatagramAndWritesNothing()
    {
        FakeSyslogNetwork network = new();
        MemoryStream output = new();

        TransferResult result = await ExecuteAsync(network, Context(output: output));

        Assert.AreEqual(TransferResult.Success(0), result);
        CollectionAssert.AreEqual(new[] { Hello }, network.Datagrams);
        CollectionAssert.AreEqual(new[] { "udp collector:514", "dispose" }, network.Actions);
        Assert.AreEqual(0, output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadOverTcp_FramesEveryLineOnOneConnectionThenClosesIt()
    {
        FakeSyslogNetwork network = new();

        // As the composition gives a -T: the upload held to its length around the --syslog-transport context, which must still be found (BL-7511).
        ITransferContext given = new SyslogContext(Context(data: null), "TCP").WithUpload(new MemoryStream("one\n\ntwo\n"u8.ToArray()));
        TransferResult result = await ExecuteAsync(network, given);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(
            "46 <13>1 2026-12-25T10:00:00Z web1 curl - - - one46 <13>1 2026-12-25T10:00:00Z web1 curl - - - two",
            network.StreamText);
        CollectionAssert.AreEqual(new[] { "tcp collector:514", "shutdown", "dispose" }, network.Actions);
    }

    [TestMethod]
    public async Task ExecuteAsync_EmptyData_SendsAMessageWithNoText()
    {
        FakeSyslogNetwork network = new();

        await ExecuteAsync(network, Context(data: ""));

        CollectionAssert.AreEqual(new[] { "<13>1 2026-12-25T10:00:00Z web1 curl - - -" }, network.Datagrams);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("\n\r\n")]
    public async Task ExecuteAsync_UploadWithNoLineThatHasText_OpensNothingAndSucceeds(string upload)
    {
        FakeSyslogNetwork network = new();

        await AssertFailsAsync(CurlExitCode.Ok, network, Context(data: null, upload: upload));

        Assert.IsEmpty(network.Actions);
    }

    [TestMethod]
    public async Task ExecuteAsync_NeitherDataNorUpload_EndsWithExit2()
    {
        FakeSyslogNetwork network = new();

        await AssertFailsAsync(CurlExitCode.FailedInit, network, Context(data: null));

        Assert.IsEmpty(network.Actions);
    }

    [TestMethod]
    public async Task ExecuteAsync_UnknownTransport_EndsWithExit2()
    {
        FakeSyslogNetwork network = new();

        TransferResult result = await AssertFailsAsync(CurlExitCode.FailedInit, network, new SyslogContext(Context(), "sctp"));

        StringAssert.Contains(result.ErrorMessage, "udp, tcp", StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("syslog://user@collector/")]
    [DataRow("syslog://user:password@collector/")]
    public async Task ExecuteAsync_LoginInUrl_EndsWithExit4(string url)
    {
        await AssertFailsAsync(CurlExitCode.NotBuiltIn, new FakeSyslogNetwork(), Context(url));
    }

    [TestMethod]
    public async Task ExecuteAsync_Credentials_EndsWithExit4()
    {
        await AssertFailsAsync(
            CurlExitCode.NotBuiltIn,
            new FakeSyslogNetwork(),
            new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), PostData = new byte[1], Credentials = new NetworkCredential("u", "p") });
    }

    [TestMethod]
    public async Task ExecuteAsync_SslRequired_EndsWithExit64()
    {
        FakeSyslogNetwork network = new();

        await AssertFailsAsync(
            CurlExitCode.UseSslFailed,
            network,
            new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), PostData = new byte[1], SslLevel = TransportSecurityLevel.Required });

        Assert.IsEmpty(network.Actions);
    }

    [TestMethod]
    public async Task ExecuteAsync_UrlTheSpecRefuses_EndsWithExit3()
    {
        FakeSyslogNetwork network = new();

        await AssertFailsAsync(CurlExitCode.UrlMalformat, network, Context("syslog://collector/?severity=loud"));

        Assert.IsEmpty(network.Actions);
    }

    [TestMethod]
    public async Task ExecuteAsync_Range_IsRefusedAsForEveryWholeResultTransfer()
    {
        await AssertFailsAsync(
            CurlExitCode.NotBuiltIn,
            new FakeSyslogNetwork(),
            new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), PostData = new byte[1], RangeText = "0-1" });
    }

    [TestMethod]
    [DataRow("udp")]
    [DataRow("tcp")]
    public async Task ExecuteAsync_HostNotFound_EndsWithExit6(string transport)
    {
        FakeSyslogNetwork network = new()
        {
            DatagramFailure = DatagramOpenResult.Failed(CurlExitCode.CouldntResolveHost, "Could not resolve host: collector"),
            ConnectFailure = ConnectResult.Failed(CurlExitCode.CouldntResolveHost, "Could not resolve host: collector"),
        };

        TransferResult result = await AssertFailsAsync(CurlExitCode.CouldntResolveHost, network, new SyslogContext(Context(), transport));

        Assert.AreEqual("Could not resolve host: collector", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_TcpRefused_EndsWithExit7()
    {
        FakeSyslogNetwork network = new() { ConnectFailure = ConnectResult.Refused("Failed to connect") };

        await AssertFailsAsync(CurlExitCode.CouldntConnect, network, new SyslogContext(Context(), "tcp"));
    }

    [TestMethod]
    public async Task ExecuteAsync_DatagramTooLarge_EndsWithExit55()
    {
        FakeSyslogNetwork network = new() { SendFailure = new SocketException((int)SocketError.MessageSize) };

        TransferResult result = await AssertFailsAsync(CurlExitCode.SendError, network, Context());

        StringAssert.StartsWith(result.ErrorMessage, "Send failure: ", StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("udp")]
    [DataRow("tcp")]
    public async Task ExecuteAsync_SendThatFailsOnAStream_EndsWithExit55(string transport)
    {
        FakeSyslogNetwork network = new() { SendFailure = new IOException("broken") };

        TransferResult result = await AssertFailsAsync(CurlExitCode.SendError, network, new SyslogContext(Context(), transport));

        Assert.AreEqual("Failed sending data to the peer", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_CloseThatFails_EndsWithExit55()
    {
        FakeSyslogNetwork network = new() { CloseFailure = new IOException("broken") };

        await AssertFailsAsync(CurlExitCode.SendError, network, new SyslogContext(Context(), "tcp"));
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadThatCannotBeRead_EndsWithExit26()
    {
        await AssertFailsAsync(
            CurlExitCode.ReadError,
            new FakeSyslogNetwork(),
            new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), Upload = new UnreadableStream() });
    }

    [TestMethod]
    public async Task ExecuteAsync_TcpThroughAProxy_AsksTheConnectorToTunnel()
    {
        FakeSyslogNetwork network = new();
        ProxyEndpoint proxy = new(ProxyKind.Http, "proxy", 8080, null);

        await ExecuteAsync(network, new SyslogContext(new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), PostData = new byte[1], Proxy = proxy }, "tcp"));

        Assert.AreSame(proxy, network.ConnectProxy);
    }

    [TestMethod]
    public async Task ExecuteAsync_UdpThroughASocks4Proxy_EndsWithExit97AndSendsNothing()
    {
        FakeSyslogNetwork network = new();
        ProxyEndpoint proxy = new(ProxyKind.Socks4, "proxy", 1080, null);

        await AssertFailsAsync(
            CurlExitCode.Proxy,
            network,
            new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), PostData = new byte[1], Proxy = proxy });

        Assert.IsEmpty(network.Actions);
    }

    [TestMethod]
    public async Task TransportFor_UdpThroughAnHttpProxy_GoesThroughItsTunnel()
    {
        FakeSyslogNetwork network = new();
        ProxyEndpoint proxy = new(ProxyKind.Http, "proxy", 8080, null);
        TransferContext context = new() { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), Proxy = proxy };
        ISyslogTransport transport = SyslogTransportSelection.TransportFor("udp", Services(network), context);

        await using ISyslogChannel channel = await transport.OpenAsync("collector", 514, context);

        CollectionAssert.AreEqual(new[] { "tunnel collector:514" }, network.Actions);
        Assert.AreSame(proxy, network.ConnectProxy);
    }

    [TestMethod]
    public void SupportedSchemes_AreSyslogAndSyslogs()
    {
        IProtocolHandler handler = SyslogExtension.CreateHandler(Services(new FakeSyslogNetwork()));

        CollectionAssert.AreEqual(new[] { "syslog", "syslogs" }, handler.SupportedSchemes.ToArray());
    }

    [TestMethod]
    public void Description_SaysSentIsNotReceived()
    {
        StringAssert.Contains(SyslogExtension.Description.Summary, "exit 0 means sent, not received", StringComparison.Ordinal);
        StringAssert.Contains(SyslogExtension.Description.Summary, "can be lost unnoticed", StringComparison.Ordinal);
        StringAssert.Contains(SyslogExtension.TransportOption.Help, "sent, not received", StringComparison.Ordinal);
        StringAssert.Contains(SyslogExtension.TransportOption.Help, "can be lost unnoticed", StringComparison.Ordinal);
    }

    private sealed class UnreadableStream : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new IOException("unreadable");
    }
}
