using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The real TLS settings of the Windows the test runs on, read and not changed: the hand-built client offers nothing there that
/// Windows' own TLS, as <see cref="SslStream" /> runs it, does not offer (BL-7590, ADR-2037).
/// </summary>
[TestClass]
public sealed class WindowsTlsPolicyIntegrationTests
{
    [TestMethod]
    [TestCategory("Integration")]
    [OSCondition(OperatingSystems.Windows)]
    public async Task AuthenticateAsClientAsync_ThisComputersSettings_OffersOnlyWhatSslStreamOffers()
    {
        var system = await SslStreamHelloAsync();
        var handBuilt = await HandBuiltHelloAsync();

        Assert.IsNotEmpty(handBuilt.CipherSuites);
        AssertOnlyFrom(system.CipherSuites, handBuilt.CipherSuites, "suites");
        AssertOnlyFrom(Groups(system), Groups(handBuilt), "groups");
        AssertOnlyFrom(Schemes(system), Schemes(handBuilt), "signature algorithms");
        AssertOnlyFrom(Versions(system), Versions(handBuilt), "versions");
    }

    private static void AssertOnlyFrom(IEnumerable<ushort> allowed, IEnumerable<ushort> offered, string what)
    {
        ushort[] system = [.. allowed];
        ushort[] handBuilt = [.. offered];
        Console.WriteLine($"{what}: SslStream {Hexadecimal(system)}; hand-built {Hexadecimal(handBuilt)}");
        CollectionAssert.IsSubsetOf(handBuilt, system, what);
    }

    private static string Hexadecimal(ushort[] codes) => string.Join(' ', codes.Select(code => $"{code:x4}"));

    private static async Task<ClientHello> SslStreamHelloAsync()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var hello = ReceiveHelloAsync(server);
        await using var sslStream = new SslStream(client);
        await Assert.ThrowsAsync<Exception>(() => sslStream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
        {
            TargetHost = "localhost",
            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
        }));
        return await hello;
    }

    private static async Task<ClientHello> HandBuiltHelloAsync()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var hello = ReceiveHelloAsync(server);
        var provider = new HandBuiltTlsProvider(new TlsClientOptions(Insecure: true), TimeProvider.System);
        var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, new IPEndPoint(IPAddress.Loopback, 443)), "localhost", CancellationToken.None);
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
