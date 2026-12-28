using System.Net;
using Curl.Networking.Fakes;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Pins where <see cref="SslStreamTlsProvider" /> writes the Schannel build's <c>ALPN: curl offers</c> line: before the
/// handshake, so a handshake that never finishes still has it, as Windows curl 8.23.0 (Schannel)'s <c>-v -k -m 3</c> does against a server
/// that never answers (measured, BL-7524 Notes).
/// </summary>
[TestClass]
public sealed class SslStreamTlsProviderAlpnOfferTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(true, 1)]
    [DataRow(false, 0)]
    public async Task AuthenticateAsClientAsync_HandshakeThatNeverFinishes_HasTheOfferOnlyUnderTheSchannelBuild(bool matchesSchannelBuild, int expected)
    {
        var provider = new SslStreamTlsProvider(new TlsClientOptions(Insecure: true), matchesSchannelBuild)
        {
            AuthenticateSslStreamAsClientAsync = (_, _, _) => throw new OperationCanceledException(),
        };
        var events = new RecordingTransferEvents();
        var (client, _) = InMemoryDuplexStream.CreatePair();

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(async () => await provider.AuthenticateAsClientAsync(
            new StreamConnection(client, new IPEndPoint(IPAddress.Loopback, 443)), "127.0.0.1", events, isProxy: false, ["http/1.1"], CancellationToken.None));

        int offers = events.Info.Count(line => line == "ALPN: curl offers http/1.1");
        Diagnostics.Act("offer lines", offers);
        Assert.AreEqual(expected, offers);
    }
}
