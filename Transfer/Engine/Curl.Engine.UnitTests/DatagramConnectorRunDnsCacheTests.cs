using System.Net;
using Curl.Api.Options.Http;
using Curl.Api.Options.Network;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins BL-7547: the datagram connector a run's transports open <c>tftp://</c> channels through answers from the DNS
/// cache its TCP connector uses, both on the network's sockets and over a caller's own <see cref="EngineDialing" />.
/// </summary>
[TestClass]
public sealed class DatagramConnectorRunDnsCacheTests
{
    [TestMethod]
    [DataRow(false, DisplayName = "the network's connector")]
    [DataRow(true, DisplayName = "a caller's connector")]
    public async Task CreateTransports_ATftpOpenAfterAnotherOfTheSameHost_IsAnsweredFromTheRunsCache(bool isDialing)
    {
        SystemDnsResolver resolver = new();
        EngineDialing? dialing = isDialing ? new(new TcpDialer(), resolver, new UdpDatagramConnector(resolver, TimeProvider.System)) : null;
        DnsCache runDnsCache = new();

        DatagramResolution first = await OpenAsync(dialing, runDnsCache);
        DatagramResolution second = await OpenAsync(dialing, runDnsCache);

        Assert.IsFalse(first.IsFromDnsCache);
        Assert.IsTrue(second.IsFromDnsCache);
    }

    // Opens a UDP channel to a loopback port, sending nothing, through the transports of one option group.
    private static async Task<DatagramResolution> OpenAsync(EngineDialing? dialing, DnsCache runDnsCache)
    {
        CurlTransports transports = EngineComposition.CreateTransports(new(false, false, null, null), new EasyNetworkOptions(), new(), new EasyHttpOptions(), new(), new(), TimeProvider.System, runConnections: null, tlsSessions: null, diagnosticLog: null, runDnsCache, easyErrorText: null, traces: null, static lookUps => lookUps, dialing);
        DatagramOpenResult opened = await transports.UdpDatagramConnector.OpenAsync("127.0.0.1", 69, CancellationToken.None);
        await opened.Channel!.DisposeAsync();
        return opened.Resolution!;
    }
}
