using System.Net;
using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.Options;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Engine.UnitTests;

/// <summary>
/// BL-6103: a <c>tftp</c> transfer through a SOCKS proxy resolves the proxy's name before it fails, so a name that
/// does not resolve is exit 5 with the phase times at the end, and one that does is exit 97 with nothing recorded as
/// the transfer's connection, as curl 8.22.0 prints an empty <c>%{remote_ip}</c> for it.
/// </summary>
[TestClass]
public sealed class TftpUnresolvedSocksProxyTests
{
    [TestMethod]
    public async Task PerformAsync_SocksProxyNameDoesNotResolve_FailsWithCouldNotResolveProxyTimedAtTheEnd()
    {
        RecordingDatagramConnector datagrams = new(CurlExitCode.CouldntResolveHost, "Could not resolve host: nonexistent.invalid");
        await using ManagedCurlEngine engine = CreateEngine(datagrams);
        await using IEasyTransfer transfer = CreateTransfer(engine, "socks5://nonexistent.invalid:1");

        CurlCode code = await transfer.PerformAsync(CancellationToken.None);

        Assert.AreEqual(CurlCode.CouldntResolveProxy, code);
        Assert.AreEqual("Could not resolve proxy: nonexistent.invalid", transfer.ErrorText);
        CollectionAssert.AreEqual(new[] { ("nonexistent.invalid", 1) }, datagrams.Opens);
        Assert.IsGreaterThan(TimeSpan.Zero, transfer.Info.PreTransferTime);
        Assert.IsGreaterThan(TimeSpan.Zero, transfer.Info.StartTransferTime);
        Assert.AreEqual(0, transfer.Info.NumConnects);
        Assert.AreEqual(1, transfer.Info.UsedProxy);
    }

    [TestMethod]
    public async Task PerformAsync_SocksProxyNameResolves_FailsWithSendFailureRecordingNoRemoteEnd()
    {
        ScriptedDatagramConnector datagrams = new(new IPEndPoint(IPAddress.Loopback, 1), new IPEndPoint(IPAddress.Loopback, 1));
        await using ManagedCurlEngine engine = CreateEngine(datagrams);
        await using IEasyTransfer transfer = CreateTransfer(engine, "socks5://127.0.0.1:1");

        CurlCode code = await transfer.PerformAsync(CancellationToken.None);

        Assert.AreEqual(CurlCode.Proxy, code);
        Assert.AreEqual("Send failure: Socket is not connected", transfer.ErrorText);
        Assert.IsTrue(string.IsNullOrEmpty(transfer.Info.PrimaryIp), transfer.Info.PrimaryIp);
        Assert.AreEqual(1, transfer.Info.NumConnects);
        Assert.AreEqual(1, transfer.Info.UsedProxy);
        Assert.AreEqual(TimeSpan.Zero, transfer.Info.ConnectTime);
        Assert.IsGreaterThan(TimeSpan.Zero, transfer.Info.NameLookupTime);
        Assert.IsGreaterThan(TimeSpan.Zero, transfer.Info.PreTransferTime);
        Assert.IsGreaterThan(TimeSpan.Zero, transfer.Info.TotalTime);
    }

    private static IEasyTransfer CreateTransfer(ManagedCurlEngine engine, string proxy)
    {
        IEasyTransfer transfer = engine.CreateEasy();
        transfer.Options = new EasyOptions
        {
            Network = new() { Url = "tftp://127.0.0.1:1/x" },
            Proxy = new() { Proxy = proxy },
        };

        return transfer;
    }

    private static ManagedCurlEngine CreateEngine(IDatagramConnector datagrams) =>
        new(TimeProvider.System, (_, _, cookies) => new ProtocolDispatcher(EngineComposition.CreateProtocolHandlers(
            new RecordingConnector(CurlExitCode.CouldntConnect, "Could not connect to server"),
            datagrams,
            new PassThroughTlsProvider(),
            new LoopbackDnsResolver(),
            cookies)), readEnvironmentVariable: _ => null);
}
