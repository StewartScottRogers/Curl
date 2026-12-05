using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.Options;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Engine.UnitTests;

/// <summary>
/// BL-6135: a <c>tftp</c> transfer to a host that does not resolve opens no socket, so it counts no connection, as
/// curl 8.22.0 prints 0 for <c>%{num_connects}</c>.
/// </summary>
[TestClass]
public sealed class TftpUnresolvedHostTests
{
    [TestMethod]
    public async Task PerformAsync_HostDoesNotResolve_FailsWithCouldNotResolveHostCountingNoConnection()
    {
        RecordingDatagramConnector datagrams = new(CurlExitCode.CouldntResolveHost, "Could not resolve host: nonexistent.invalid");
        await using ManagedCurlEngine engine = new(TimeProvider.System, (_, _, cookies) => new ProtocolDispatcher(EngineComposition.CreateProtocolHandlers(
            new RecordingConnector(CurlExitCode.CouldntConnect, "Could not connect to server"),
            datagrams,
            new PassThroughTlsProvider(),
            new LoopbackDnsResolver(),
            cookies)), readEnvironmentVariable: _ => null);
        await using IEasyTransfer transfer = engine.CreateEasy();
        transfer.Options = new EasyOptions { Network = new() { Url = "tftp://nonexistent.invalid/x" } };

        CurlCode code = await transfer.PerformAsync(CancellationToken.None);

        Assert.AreEqual(CurlCode.CouldntResolveHost, code);
        Assert.AreEqual("Could not resolve host: nonexistent.invalid", transfer.ErrorText);
        CollectionAssert.AreEqual(new[] { ("nonexistent.invalid", 69) }, datagrams.Opens);
        Assert.AreEqual(0, transfer.Info.NumConnects);
    }
}
