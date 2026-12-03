using System.Net;
using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins what <see cref="UdpDatagramConnector" /> says the host resolved to
/// (<see cref="DatagramOpenResult.Resolution" />, BL-6224), which the TFTP handler reports as curl's
/// <c>Host H:P was resolved.</c> lines.
/// </summary>
[TestClass]
public sealed class UdpDatagramConnectorResolutionTests
{
    [TestMethod]
    public async Task OpenAsync_LookedUpHost_GivesTheResolverAddressesAsNotFromAResolveEntry()
    {
        var connector = Connector(new FakeDnsResolver(IPAddress.IPv6Loopback, IPAddress.Loopback));

        var result = await connector.OpenAsync("localhost", 45069, CancellationToken.None);

        var resolution = result.Resolution!;
        Assert.AreEqual("localhost", resolution.Host);
        Assert.AreEqual(45069, resolution.Port);
        CollectionAssert.AreEqual(new[] { IPAddress.IPv6Loopback, IPAddress.Loopback }, resolution.Addresses.ToArray());
        Assert.IsFalse(resolution.IsFromResolveEntry);
    }

    [TestMethod]
    public async Task OpenAsync_ResolveEntry_GivesItsAddressesAsFromAResolveEntry()
    {
        var connector = Connector(new FakeDnsResolver(IPAddress.IPv6Loopback), ResolveOverrides.Parse(["localhost:45069:127.0.0.1"]));

        var result = await connector.OpenAsync("localhost", 45069, CancellationToken.None);

        var resolution = result.Resolution!;
        CollectionAssert.AreEqual(new[] { IPAddress.Loopback }, resolution.Addresses.ToArray());
        Assert.IsTrue(resolution.IsFromResolveEntry);
    }

    [TestMethod]
    public async Task OpenAsync_ConnectToMapping_GivesTheMappedHostAndPort()
    {
        var connector = Connector(new FakeDnsResolver(IPAddress.Loopback), connectToMappings: new ConnectToMappings(["a.test:69:b.test:6969"]));

        var result = await connector.OpenAsync("a.test", 69, CancellationToken.None);

        Assert.AreEqual("b.test", result.Resolution!.Host);
        Assert.AreEqual(6969, result.Resolution.Port);
    }

    [TestMethod]
    public async Task OpenAsync_NoSocketCanBeOpened_FailsWithExit7AndStillGivesTheResolution()
    {
        var connector = new UdpDatagramConnector(
            new FakeDnsResolver(IPAddress.Loopback),
            new ManualTimeProvider(),
            _ => throw new SocketException());

        var result = await connector.OpenAsync("localhost", 45069, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        CollectionAssert.AreEqual(new[] { IPAddress.Loopback }, result.Resolution!.Addresses.ToArray());
    }

    [TestMethod]
    public async Task OpenAsync_HostDoesNotResolve_GivesNoResolution()
    {
        var result = await Connector(new FakeDnsResolver()).OpenAsync("nowhere.invalid", 69, CancellationToken.None);

        Assert.IsNull(result.Resolution);
    }

    private static UdpDatagramConnector Connector(
        IDnsResolver resolver, ResolveOverrides? resolveOverrides = null, ConnectToMappings? connectToMappings = null) =>
        new(resolver, new ManualTimeProvider(), endPoint => new FakeDatagramChannel(endPoint), resolveOverrides, connectToMappings);
}
