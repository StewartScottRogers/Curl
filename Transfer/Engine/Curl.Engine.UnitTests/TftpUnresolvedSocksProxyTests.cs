using System.Net;
using System.Text;
using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.Options;
using Curl.Core;
using Curl.Networking;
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
    public async Task PerformAsync_SocksProxyNameDoesNotResolve_FailsWithCouldNotResolveProxyLeavingPreAndStartTransferZero()
    {
        RecordingDatagramConnector datagrams = new(CurlExitCode.CouldntResolveHost, "Could not resolve host: nonexistent.invalid");
        await using ManagedCurlEngine engine = CreateEngine(datagrams);
        await using IEasyTransfer transfer = CreateTransfer(engine, "socks5://nonexistent.invalid:1");

        CurlCode code = await transfer.PerformAsync(CancellationToken.None);

        Assert.AreEqual(CurlCode.CouldntResolveProxy, code);
        Assert.AreEqual("Could not resolve proxy: nonexistent.invalid", transfer.ErrorText);
        CollectionAssert.AreEqual(new[] { ("nonexistent.invalid", 1) }, datagrams.Opens);
        Assert.AreEqual(TimeSpan.Zero, transfer.Info.PreTransferTime);
        Assert.AreEqual(TimeSpan.Zero, transfer.Info.StartTransferTime);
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
        Assert.StartsWith("Send failure: ", transfer.ErrorText); // The words are the platform's (BL-7546).
        Assert.IsTrue(string.IsNullOrEmpty(transfer.Info.PrimaryIp), transfer.Info.PrimaryIp);
        Assert.AreEqual(1, transfer.Info.NumConnects);
        Assert.AreEqual(1, transfer.Info.UsedProxy);
        Assert.AreEqual(TimeSpan.Zero, transfer.Info.ConnectTime);
        Assert.IsGreaterThan(TimeSpan.Zero, transfer.Info.NameLookupTime);
        Assert.IsGreaterThan(TimeSpan.Zero, transfer.Info.PreTransferTime);
        Assert.IsGreaterThan(TimeSpan.Zero, transfer.Info.TotalTime);
    }

    [TestMethod]
    public async Task PerformAsync_TwoTransfersThroughOnePool_ReportTheProxysResolveThenTheDnsCacheLine()
    {
        // Measured (BL-6136): curl 8.22.0 -sS -v -x socks5h://localhost:1 tftp://127.0.0.1:1/x tftp://127.0.0.1:1/y.
        ScriptedDatagramConnector datagrams = new(new IPEndPoint(IPAddress.Loopback, 1), new IPEndPoint(IPAddress.Loopback, 1));
        await using PoolingConnector pool = new(
            new TcpConnector(new LoopbackDnsResolver(), new TcpDialer(), new PassThroughTlsProvider(), TimeProvider.System),
            TimeProvider.System);
        await using ManagedCurlEngine engine = CreateEngine(datagrams, pool);

        string[] first = await VerboseLinesAsync(engine);
        string[] second = await VerboseLinesAsync(engine);

        string[] resolved = ["Host localhost:1 was resolved.\n", "IPv6: (none)\n", "IPv4: 127.0.0.1\n", "  Trying 127.0.0.1:1...\n"];
        CollectionAssert.AreEqual(resolved, first.Take(4).ToArray());
        CollectionAssert.AreEqual(
            new[] { "Hostname localhost was found in DNS cache\n" }.Concat(resolved).ToArray(), second.Take(5).ToArray());
    }

    private static async Task<string[]> VerboseLinesAsync(ManagedCurlEngine engine)
    {
        List<string> lines = [];
        await using IEasyTransfer transfer = CreateTransfer(engine, "socks5h://localhost:1");
        transfer.Options = transfer.Options with
        {
            Behaviour = new() { Verbose = true },
            Callbacks = new()
            {
                Debug = (type, data) =>
                {
                    if (type == CurlInfoType.Text)
                    {
                        lines.Add(Encoding.UTF8.GetString(data));
                    }

                    return 0;
                },
            },
        };

        await transfer.PerformAsync(CancellationToken.None);

        return [.. lines];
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

    private static ManagedCurlEngine CreateEngine(IDatagramConnector datagrams, IConnector? connector = null) =>
        new(TimeProvider.System, (_, _, cookies) => new ProtocolDispatcher(EngineComposition.CreateProtocolHandlers(
            connector ?? new RecordingConnector(CurlExitCode.CouldntConnect, "Could not connect to server"),
            datagrams,
            new PassThroughTlsProvider(),
            new LoopbackDnsResolver(),
            cookies)), readEnvironmentVariable: _ => null);
}
