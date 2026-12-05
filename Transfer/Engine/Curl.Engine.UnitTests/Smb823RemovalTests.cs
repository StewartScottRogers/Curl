using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Engine;

/// <summary>
/// Pins BL-6189 (ADR-1528, decision 2) through the composed handlers: curl 8.23.0 dropped SMB, so
/// <see cref="EngineComposition" /> registers no handler for <c>smb</c> or <c>smbs</c> and the engine's
/// protocol list names neither.
/// </summary>
[TestClass]
public sealed class Smb823RemovalTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void CreateProtocolHandlers_Composed_ServesNeitherSmbNorSmbs()
    {
        IReadOnlyList<EndPointReportingProtocolHandler> handlers = [.. EngineComposition.CreateProtocolHandlers(
            new RecordingConnector(CurlExitCode.CouldntConnect, "refused"),
            new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "refused"),
            new PassThroughTlsProvider(),
            new LoopbackDnsResolver()).Cast<EndPointReportingProtocolHandler>()];

        string[] schemes = [.. handlers.SelectMany(handler => handler.SupportedSchemes)];
        Diagnostics.Assert("smb or smbs served", "False False", $"{schemes.Contains("smb")} {schemes.Contains("smbs")}");
        CollectionAssert.DoesNotContain(schemes, "smb");
        CollectionAssert.DoesNotContain(schemes, "smbs");
    }

    [TestMethod]
    [DataRow("smb://127.0.0.1:1/share/x")]
    [DataRow("smbs://127.0.0.1:1/share/x")]
    public async Task DispatchAsync_SmbUrl_IsNotSupported(string url)
    {
        RecordingConnector connector = new(CurlExitCode.CouldntConnect, "refused");
        ProtocolDispatcher dispatcher = new(EngineComposition.CreateProtocolHandlers(
            connector,
            new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "refused"),
            new PassThroughTlsProvider(),
            new LoopbackDnsResolver()));
        using MemoryStream output = new();

        TransferResult result = await dispatcher.DispatchAsync(new TransferContext { Url = CurlUrl.Parse(url), Output = output });

        Diagnostics.Assert("exit code", CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Assert.AreEqual(CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Assert.IsEmpty(connector.Targets);
    }
}
