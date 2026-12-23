using System.Net;
using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.WebSocketExtendedConnect.Option;
using Curl.Http2;
using Curl.Http3;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that an extension's certificate check runs on every way the Console reaches a server over QUIC
/// (ADR-1682, EXT-229): <c>--http3</c>, <c>--http3-only</c>, an <c>--alt-svc</c> entry that moves the transfer to
/// HTTP/3, and a transfer hook's own QUIC connect. A refused chain exits 60 with nothing sent to the server.
/// </summary>
[TestClass]
public sealed class ExtensionCertificateCheckOverHttp3Tests
{
    private const string Url = "https://localhost:18443/";

    private const string Refusal = "the chain has no SCT";

    private const string TcpFailure = "Failed to connect to localhost port 18443 after 0 ms: Could not connect to server";

    private static readonly ExtensionOption CheckOption = new("test-sct", ExtensionOptionArgument.None, "Test SCT");
    private static readonly IReadOnlyList<ReadOnlyMemory<byte>> Chain = [new byte[] { 0x30, 0x03, 0x02, 0x01, 0x01 }];

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly ScriptedMultiplexedStream requestStream = new(0, Http3Response("hello"));
    private readonly List<IReadOnlyList<ReadOnlyMemory<byte>>> checkedChains = [];

    private string StandardErrorText => Encoding.UTF8.GetString(standardError.ToArray());

    [TestMethod]
    [DataRow("--http3", TcpFailure)]
    [DataRow("--http3-only", Refusal)]
    public async Task RunAsync_CheckRefusesTheQuicChain_ExitsSixtyWithoutSendingTheRequest(string version, string message)
    {
        int exitCode = await RunAsync(Refusal, Chain, "-sS", version, "--test-sct", Url);

        AssertRefused(exitCode, message);
        Assert.AreSame(Chain, checkedChains[0]);
    }

    [TestMethod]
    public async Task RunAsync_CheckLetsTheQuicChainStand_TransfersOverHttp3()
    {
        int exitCode = await RunAsync(null, Chain, "-sS", "--http3-only", "--test-sct", "-w", "|%{http_version} %{num_certs}", Url);

        Assert.AreEqual(0, exitCode, StandardErrorText);
        Assert.AreEqual("hello|3 1", Encoding.UTF8.GetString(standardOutput.ToArray()));
        Assert.HasCount(1, checkedChains);
    }

    [TestMethod]
    public async Task RunAsync_QuicConnectReportsNoCertificate_IsStillPutToTheCheck()
    {
        int exitCode = await RunAsync(Refusal, null, "-sS", "--http3-only", "--test-sct", Url);

        AssertRefused(exitCode);
        Assert.IsEmpty(checkedChains.Single());
    }

    [TestMethod]
    [DataRow(18443, TcpFailure)]
    [DataRow(18444, Refusal)]
    public async Task RunAsync_AltSvcEntryMovesTheTransferToHttp3_ChecksTheQuicChain(int alternativePort, string message)
    {
        string cacheFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(cacheFile, $"h2 localhost 18443 h3 localhost {alternativePort} \"20990930 11:05:35\" 0 0\n");

            int exitCode = await RunAsync(Refusal, Chain, "-sS", "--alt-svc", cacheFile, "--test-sct", Url);

            AssertRefused(exitCode, message);
        }
        finally
        {
            File.Delete(cacheFile);
        }
    }

    [TestMethod]
    public async Task RunAsync_TransferHookOpensItsOwnQuicConnection_ChecksItsChain()
    {
        int exitCode = await RunAsync(Refusal, Chain, "-sS", "--ws-extended-connect", "h3", "--test-sct", "wss://localhost:18443/");

        AssertRefused(exitCode);
    }

    private static byte[] Http3Response(string body)
    {
        byte[] head = new QpackEncoder(0, 0).EncodeFieldSection(0, [new HeaderField(":status", "200"), new HeaderField("content-length", "5")]);
        return [.. new Http3HeadersFrame(head).ToBytes(), .. new Http3DataFrame(Encoding.Latin1.GetBytes(body)).ToBytes()];
    }

    // A race that TCP loses too ends with the QUIC attempt's exit code and the TCP attempt's message (ADR-1781).
    private void AssertRefused(int exitCode, string message = Refusal)
    {
        Assert.AreEqual(60, exitCode, StandardErrorText);
        Assert.Contains($"curl: (60) {message}", StandardErrorText);
        Assert.AreEqual(0, standardOutput.Length);
        Assert.AreEqual(0, requestStream.Written.Length, "nothing was sent to the refused server");
    }

    private Task<int> RunAsync(string? refusal, IReadOnlyList<ReadOnlyMemory<byte>>? chain, params string[] arguments)
    {
        ScriptedMultiplexedConnection quic = new(requestStream) { RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, 18443) };
        return CurlComposition.CreateRunner(
                standardOutput,
                standardError,
                new MemoryStream(),
                new ScriptedQuicConnector(MultiplexedConnectResult.Connected(quic, null, chain), new RecordingConnector(CurlExitCode.CouldntConnect, TcpFailure)),
                new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"),
                parsesAsWindowsBuild: false,
                parsesAsQuicBuild: true,
                extensionOptions: [CheckOption, WebSocketExtendedConnectExtension.Option],
                extensionTransferHookActivators: [WebSocketExtendedConnectExtension.HookFor],
                extensionCertificateCheckHookActivators: [values => values.IsGiven(CheckOption) ? new RecordingCheck(refusal, checkedChains) : null])
            .RunAsync(arguments);
    }

    private sealed class RecordingCheck(string? refusal, List<IReadOnlyList<ReadOnlyMemory<byte>>> checkedChains) : ICertificateCheckHook
    {
        public ExtensionOption Option => CheckOption;

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken)
        {
            checkedChains.Add(peerCertificates);
            return ValueTask.FromResult(refusal);
        }
    }
}
