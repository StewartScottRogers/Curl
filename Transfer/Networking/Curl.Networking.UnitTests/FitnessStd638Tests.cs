using System.Net;
using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-638 of the outside fitness review (BL-7501): <c>-4</c> and <c>-6</c> leave a numeric address of
/// the other family alone on every platform, as curl 8.24.0 does on Linux and on Windows. curl 8.18.0 on
/// Linux refused it with exit 7 (CGR-186).
/// </summary>
[TestClass]
public sealed class FitnessStd638Tests
{
    [TestMethod]
    [DataRow("127.0.0.1", AddressFamily.InterNetworkV6)]
    [DataRow("::1", AddressFamily.InterNetwork)]
    public void Dialable_LiteralOfTheOtherFamily_IsDialledAsWritten(string literal, AddressFamily family)
    {
        IPAddress[] addresses = [IPAddress.Parse(literal)];

        Assert.AreSame(addresses, AddressFamilyFilter.Dialable(literal, addresses, family));
    }

    [TestMethod]
    public void Dialable_NameUnderAFamily_KeepsOnlyThatFamily() =>
        CollectionAssert.AreEqual(
            new[] { IPAddress.IPv6Loopback },
            AddressFamilyFilter.Dialable("name.test", [IPAddress.Loopback, IPAddress.IPv6Loopback], AddressFamily.InterNetworkV6).ToArray());

    [TestMethod]
    [DataRow("127.0.0.1", AddressFamily.InterNetworkV6, null, "127.0.0.1:20001")]
    [DataRow("::1", AddressFamily.InterNetwork, null, "[::1]:20001")]
    [DataRow("x.test", AddressFamily.InterNetworkV6, "::127.0.0.1:20002", "127.0.0.1:20002")]
    public async Task ConnectAsync_ToALiteralOfTheOtherFamily_DialsIt(string host, AddressFamily family, string? connectTo, string dialled)
    {
        var dialer = new FakeTcpDialer { DialOutcome = _ => new ScriptedConnection([]) };
        var literal = IPEndPoint.Parse(dialled).Address;
        var connector = new TcpConnector(
            new FakeDnsResolver(literal),
            dialer,
            new FakeTlsProvider(),
            new ManualTimeProvider(),
            connectToMappings: connectTo is null ? null : new ConnectToMappings([connectTo]),
            addressFamily: family);

        var result = await connector.ConnectAsync(new ConnectTarget(host, 20001, UseTls: false), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(dialled, dialer.DialedEndPoints.Single().ToString());
    }
}
