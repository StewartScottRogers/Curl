using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Api.Options.Tls;
using Curl.Console;
using Curl.Networking;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;
using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Engine;

// Pins that a handshake with an HTTPS proxy offers the session the run received from it, under the same --proxy-* settings
// only (BL-7289, ADR-1916). Each connection closes after the ClientHello, so an offered session is one gone from the cache.
public sealed partial class EngineCompositionTests
{
    private static readonly Lock s_authorityFileLock = new();

    private const string AnyPin = "sha256//AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";

    [TestMethod]
    public async Task CreateTransports_SecondHandshakeWithTheHttpsProxy_OffersTheRunsSession()
    {
        bool isOffered = await OffersProxySessionAsync([], []);

        Diagnostics.Assert("offered", true, isOffered);
        Assert.IsTrue(isOffered);
    }

    [TestMethod]
    [DataRow("--proxy-insecure")]
    [DataRow("--proxy-cacert")]
    [DataRow("--proxy-cert")]
    [DataRow("--proxy-pinnedpubkey")]
    public async Task CreateTransports_ProxySettingAddedOrRemoved_DoesNotOfferTheSession(string option)
    {
        string[] changed = option switch
        {
            "--proxy-insecure" => [option],
            "--proxy-cacert" => [option, WriteAuthority("another")],
            "--proxy-cert" => [option, s_clientCertificateFile, "--proxy-cert-type", "P12", "--proxy-pass", "right"],
            _ => [option, AnyPin],
        };

        bool whenAdded = await OffersProxySessionAsync([], changed);
        bool whenRemoved = await OffersProxySessionAsync(changed, []);
        bool whenKept = await OffersProxySessionAsync(changed, changed);

        Diagnostics.Act("offered when added, removed, kept", (whenAdded, whenRemoved, whenKept));
        Assert.IsFalse(whenAdded);
        Assert.IsFalse(whenRemoved);
        Assert.IsTrue(whenKept);
    }

    [TestMethod]
    public async Task CreateTransports_NoSessionId_DoesNotOfferTheProxysSession()
    {
        bool isOffered = await OffersProxySessionAsync([], ["--no-sessionid"]);

        Diagnostics.Assert("offered", false, isOffered);
        Assert.IsFalse(isOffered);
    }

    private async Task<bool> OffersProxySessionAsync(string[] receivedUnder, string[] offeredUnder)
    {
        TlsSessionCache sessions = new(TimeProvider.System);
        ProxyHelloConnection connection = new();

        // Off Windows the provider adds this computer's openssl.cnf and its security level to the settings.
        TlsClientOptions settings = ((HandBuiltTlsProvider)ProxySessionTransports(receivedUnder, sessions).ProxyTlsProvider).Options;
        sessions.Add(
            TlsSessionCache.PeerKey("127.0.0.1", connection.TlsSessionPeer, settings),
            new TlsSessionRecord(0x0304, 0x1301, new byte[32], new byte[32], [1, 2, 3], 7200, 0, 0, TimeProvider.System.GetUtcNow()));

        ConnectResult result = await ProxySessionTransports(offeredUnder, sessions).ProxyTlsProvider.AuthenticateAsClientAsync(connection, "127.0.0.1", CancellationToken.None);

        Diagnostics.Act("handshake ended with", (result.ExitCode, result.ErrorMessage));
        Assert.IsTrue(connection.WasHelloSent, "The handshake failed before its ClientHello.");
        return sessions.ListSessions().Count == 0;
    }

    // A TLS 1.0 minimum runs the proxy's handshake on the hand-built client on every platform.
    private static CurlTransports ProxySessionTransports(string[] proxyArguments, TlsSessionCache sessions)
    {
        var options = Parse(["-x", HttpsProxyUrl, "--proxy-cacert", WriteAuthority("first"), .. proxyArguments, ProxiedUrl]);
        EasyTlsOptions tls = EasyOptionsFromCommandLine.TlsOf(options);
        return EngineComposition.CreateTransports(
            EasyOptionsFromCommandLine.ToolOptionsOf(options),
            EasyOptionsFromCommandLine.NetworkOf(options),
            tls with { Proxy = tls.Proxy with { SslVersion = SslVersion.Tls10 } },
            EasyOptionsFromCommandLine.HttpOf(options),
            EasyOptionsFromCommandLine.ProxyOf(options),
            EasyOptionsFromCommandLine.AuthenticationOf(options),
            TimeProvider.System,
            tlsSessions: sessions);
    }

    private static string WriteAuthority(string name)
    {
        // The tests of this class run at once and share the files.
        using Lock.Scope held = s_authorityFileLock.EnterScope();
        string file = Path.Combine(s_directory, $"{name}-ca.pem");
        if (!File.Exists(file))
        {
            using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            using X509Certificate2 authority = new CertificateRequest($"CN={name}", key, HashAlgorithmName.SHA256)
                .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(10));
            File.WriteAllText(file, authority.ExportCertificatePem());
        }

        return file;
    }

    // A connection to the HTTPS proxy whose peer closes once the ClientHello has been sent.
    private sealed class ProxyHelloConnection : IConnection
    {
        public bool WasHelloSent { get; private set; }

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public TlsSessionPeer TlsSessionPeer { get; } = new("https-proxy", "127.0.0.1", 47606);

        TlsSessionPeer? IConnection.TlsSessionPeer => TlsSessionPeer;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => ValueTask.FromResult(0);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            WasHelloSent = true;
            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
