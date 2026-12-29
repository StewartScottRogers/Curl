using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The real TLS settings of the Windows the test runs on, read and not changed: the hand-built client offers nothing there that
/// Windows' own TLS, as <see cref="SslStream" /> runs it, does not offer, and leaves out nothing of its profile that it does (BL-7590, ADR-2042).
/// </summary>
[TestClass]
public sealed class WindowsTlsPolicyIntegrationTests
{
    // A name no other test uses: Schannel offers TLS 1.2 alone to a host this process already has a TLS 1.2 session with.
    private const string UnvisitedHost = "windows-tls-settings.test";

    [TestMethod]
    [TestCategory("Integration")]
    [OSCondition(OperatingSystems.Windows)]
    public async Task AuthenticateAsClientAsync_ThisComputersSettings_OffersWhatSslStreamOffersOfItsProfile()
    {
        var system = await SslStreamHelloAsync();
        var handBuilt = await HandBuiltHelloAsync();

        Assert.IsNotEmpty(handBuilt.CipherSuites);
        AssertSame(system.CipherSuites, handBuilt.CipherSuites, ClientHelloProfile.Schannel.CipherSuites, "suites");
        AssertSame(Groups(system), Groups(handBuilt), ClientHelloProfile.Schannel.SupportedGroups, "groups");
        AssertSame(Schemes(system), Schemes(handBuilt), ClientHelloProfile.Schannel.SignatureAlgorithms, "signature algorithms");
        AssertSame(Versions(system), Versions(handBuilt), [0x0304, 0x0303], "versions");
    }

    private static void AssertSame(IEnumerable<ushort> allowed, IEnumerable<ushort> offered, IReadOnlyList<ushort> profile, string what)
    {
        ushort[] system = [.. allowed];
        ushort[] handBuilt = [.. offered];
        var lists = $"{what}: SslStream {Hexadecimal(system)}; hand-built {Hexadecimal(handBuilt)}";
        Console.WriteLine(lists);
        CollectionAssert.IsSubsetOf(handBuilt, system, lists);
        CollectionAssert.IsSubsetOf(system.Intersect(profile).ToArray(), handBuilt, lists);
    }

    private static string Hexadecimal(ushort[] codes) => string.Join(' ', codes.Select(code => $"{code:x4}"));

    private static async Task<ClientHello> SslStreamHelloAsync()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var hello = ReceiveHelloAsync(server);
        await using var sslStream = new SslStream(client);
        await Assert.ThrowsAsync<Exception>(() => sslStream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
        {
            TargetHost = UnvisitedHost,
            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
        }));
        return await hello;
    }

    private static async Task<ClientHello> HandBuiltHelloAsync()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var hello = ReceiveHelloAsync(server);
        var provider = new HandBuiltTlsProvider(new TlsClientOptions(Insecure: true), TimeProvider.System);
        var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, new IPEndPoint(IPAddress.Loopback, 443)), UnvisitedHost, CancellationToken.None);
        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        return await hello;
    }

    // Reads the first record and closes, which ends the client's handshake.
    private static async Task<ClientHello> ReceiveHelloAsync(Stream server)
    {
        var header = new byte[5];
        await server.ReadExactlyAsync(header);
        var body = new byte[(header[3] << 8) | header[4]];
        await server.ReadExactlyAsync(body);
        await server.DisposeAsync();
        return ClientHello.Decode(body[4..]).Value;
    }

    private static byte[] Data(ClientHello hello, TlsExtensionType type) => hello.Extensions.Single(extension => extension.Type == type).Data;

    private static IEnumerable<ushort> Groups(ClientHello hello) => SupportedGroupsExtension.Decode(Data(hello, TlsExtensionType.SupportedGroups)).Value;

    private static IEnumerable<ushort> Schemes(ClientHello hello) => SignatureAlgorithmsExtension.Decode(Data(hello, TlsExtensionType.SignatureAlgorithms)).Value;

    private static IEnumerable<ushort> Versions(ClientHello hello) =>
        hello.Extensions.SingleOrDefault(extension => extension.Type == TlsExtensionType.SupportedVersions) is { } versions
            ? versions.Data[1..].Chunk(2).Select(pair => (ushort)((pair[0] << 8) | pair[1]))
            : [hello.LegacyVersion];
}
