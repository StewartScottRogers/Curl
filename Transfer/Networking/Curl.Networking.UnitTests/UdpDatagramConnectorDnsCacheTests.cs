using System.Net;
using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins BL-7547: a <see cref="UdpDatagramConnector" /> given the run's <see cref="DnsCache" /> answers from it and adds
/// to it, as curl 8.24.0's <c>tftp://</c> does (measured: <c>-v tftp://127.0.0.1:20711/ok</c> twice writes
/// <c>Hostname 127.0.0.1 was found in DNS cache</c> for the second).
/// </summary>
[TestClass]
public sealed class UdpDatagramConnectorDnsCacheTests
{
    [TestMethod]
    public async Task OpenAsync_SecondOpenOfAHostAndPort_AnswersFromTheCache()
    {
        var resolver = new FakeDnsResolver(IPAddress.IPv6Loopback, IPAddress.Loopback);
        var connector = Connector(resolver).WithDnsCache(new DnsCache());

        var first = await connector.OpenAsync("h.test", 69, CancellationToken.None);
        var second = await connector.OpenAsync("H.test", 69, CancellationToken.None);
        var otherPort = await connector.OpenAsync("h.test", 70, CancellationToken.None);

        Assert.IsFalse(first.Resolution!.IsFromDnsCache);
        Assert.IsTrue(second.Resolution!.IsFromDnsCache);
        CollectionAssert.AreEqual(first.Resolution.Addresses.ToArray(), second.Resolution.Addresses.ToArray());
        Assert.IsFalse(otherPort.Resolution!.IsFromDnsCache);
        CollectionAssert.AreEqual(new[] { "h.test", "h.test" }, resolver.ResolvedHosts);
    }

    [TestMethod]
    public async Task OpenAsync_WithoutACache_LooksUpEveryTime()
    {
        var resolver = new FakeDnsResolver(IPAddress.Loopback);
        var connector = Connector(resolver);

        await connector.OpenAsync("h.test", 69, CancellationToken.None);
        var second = await connector.OpenAsync("h.test", 69, CancellationToken.None);

        Assert.IsFalse(second.Resolution!.IsFromDnsCache);
        Assert.HasCount(2, resolver.ResolvedHosts);
    }

    [TestMethod]
    public async Task OpenAsync_HostThatDoesNotResolve_IsNotCached()
    {
        var cache = new DnsCache();

        await Connector(new FakeDnsResolver()).WithDnsCache(cache).OpenAsync("nowhere.invalid", 69, CancellationToken.None);

        Assert.IsNull(cache.FindFor("nowhere.invalid", 69));
    }

    [TestMethod]
    public async Task OpenAsync_CachedEntryWithNoAddressOfTheChosenFamily_LooksUpAgain()
    {
        var cache = new DnsCache();
        cache.Store(DnsCache.KeyOf("h.test", 69), new DnsCacheEntry("h.test", 69, [IPAddress.IPv6Loopback]));
        var resolver = new FakeDnsResolver(IPAddress.Loopback);

        var opened = await Connector(resolver, AddressFamily.InterNetwork).WithDnsCache(cache).OpenAsync("h.test", 69, CancellationToken.None);

        Assert.IsFalse(opened.Resolution!.IsFromDnsCache);
        CollectionAssert.AreEqual(new[] { IPAddress.Loopback }, opened.Resolution.Addresses.ToArray());
    }

    [TestMethod]
    [DataRow("localhost", 2, DisplayName = "localhost is kept with both families")]
    [DataRow("h.test", 1, DisplayName = "a name is kept with the chosen family")]
    public async Task OpenAsync_UnderAnAddressFamily_CachesWhatTheTcpConnectorWould(string host, int addressesKept)
    {
        var cache = new DnsCache();

        await Connector(new FakeDnsResolver(IPAddress.IPv6Loopback, IPAddress.Loopback), AddressFamily.InterNetwork).WithDnsCache(cache).OpenAsync(host, 69, CancellationToken.None);

        Assert.HasCount(addressesKept, cache.FindFor(host, 69)!.Addresses);
    }

    [TestMethod]
    public async Task OpenAsync_WildcardEntryOfAnEarlierOptionGroup_Answers()
    {
        var cache = new DnsCache();
        cache.Store(DnsCache.KeyOf("*", 69), new DnsCacheEntry("*", 69, [IPAddress.Loopback]));
        var resolver = new FakeDnsResolver();

        var opened = await Connector(resolver).WithDnsCache(cache).OpenAsync("h.test", 69, CancellationToken.None);

        Assert.IsTrue(opened.Resolution!.IsFromDnsCache);
        Assert.IsEmpty(resolver.ResolvedHosts);
    }

    [TestMethod]
    public async Task WithoutLocalEnd_LeavesNoEntryInTheRunsCache()
    {
        var cache = new DnsCache();

        await Connector(new FakeDnsResolver(IPAddress.Loopback)).WithDnsCache(cache).WithoutLocalEnd().OpenAsync("kdc.test", 88, CancellationToken.None);

        Assert.IsNull(cache.FindFor("kdc.test", 88));
    }

    [TestMethod]
    public void WithDnsCache_Null_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => Connector(new FakeDnsResolver()).WithDnsCache(null!));

    private static UdpDatagramConnector Connector(IDnsResolver resolver, AddressFamily addressFamily = AddressFamily.Unspecified) =>
        new(resolver, new ManualTimeProvider(), endPoint => new FakeDatagramChannel(endPoint), addressFamily: addressFamily);
}
