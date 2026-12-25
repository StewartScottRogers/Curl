using System.Net;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins EXT-189 (ADR-1596): a <see cref="ConnectTarget" /> can ask for a handshake that checks the server certificate and
/// host name whatever <c>-k</c> says (<see cref="ConnectTarget.IgnoresInsecure" />), keeping every other trust setting, as
/// the OAuth 2.0 extension's token and device authorization endpoints need.
/// </summary>
[TestClass]
public sealed class ConnectTargetIgnoresInsecureTests
{
    private static readonly TlsClientOptions InsecureWithACaFile = new(
        Insecure: true,
        CaCertificateFile: "ca.pem",
        CaCertificateDirectory: "certs",
        PinnedPublicKey: "sha256//pin",
        ChecksHostNameWhenInsecure: true);

    [TestMethod]
    public void ConnectTarget_ByDefault_ChecksAsTheOptionsSay()
    {
        Assert.IsFalse(new ConnectTarget("localhost", 443, UseTls: true).IgnoresInsecure);
    }

    [TestMethod]
    public async Task ConnectAsync_IgnoringInsecure_RunsTheHandshakeThroughTheCheckingProvider()
    {
        var tls = new InsecureSwitchingTlsProvider();

        _ = await ConnectorOver(tls).ConnectAsync(new ConnectTarget("localhost", 443, UseTls: true) { IgnoresInsecure = true }, CancellationToken.None);

        Assert.AreEqual(0, tls.Default.HandshakeCount);
        Assert.AreEqual(1, tls.Checking.HandshakeCount);
    }

    [TestMethod]
    public async Task ConnectAsync_NotIgnoringInsecure_RunsTheHandshakeThroughTheGivenProvider()
    {
        var tls = new InsecureSwitchingTlsProvider();

        _ = await ConnectorOver(tls).ConnectAsync(new ConnectTarget("localhost", 443, UseTls: true), CancellationToken.None);

        Assert.AreEqual(1, tls.Default.HandshakeCount);
        Assert.AreEqual(0, tls.Checking.HandshakeCount);
    }

    [TestMethod]
    public void TrustedAs_AProviderThatCannotIgnoreInsecure_IsKept()
    {
        var tls = new FakeTlsProvider();

        var chosen = TcpConnector.TrustedAs(new ConnectTarget("localhost", 443, UseTls: true) { IgnoresInsecure = true }, tls);

        Assert.AreSame(tls, chosen);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TrustedAs_SslStreamProviderIgnoringInsecure_TurnsInsecureOffAndKeepsTheCaFile(bool matchesSchannelBuild)
    {
        var provider = new SslStreamTlsProvider(InsecureWithACaFile, matchesSchannelBuild);

        var chosen = (SslStreamTlsProvider)TcpConnector.TrustedAs(new ConnectTarget("localhost", 443, UseTls: true) { IgnoresInsecure = true }, provider);

        AssertChecksTheServerWithTheGivenCas(chosen.Options);
        Assert.AreEqual(InsecureWithACaFile, provider.Options);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void HandBuiltTlsProvider_WithInsecureIgnored_TurnsInsecureOffAndKeepsTheCaFile(bool matchesSchannelBuild)
    {
        var provider = NewHandBuilt(InsecureWithACaFile, matchesSchannelBuild);

        var chosen = (HandBuiltTlsProvider)provider.WithInsecureIgnored();

        AssertChecksTheServerWithTheGivenCas(chosen.Options);
        Assert.AreEqual(InsecureWithACaFile, provider.Options);
    }

    [TestMethod]
    public void TrustedAs_TrustingTheSystemStoreOnlyAndIgnoringInsecure_DoesBoth()
    {
        var provider = NewHandBuilt(InsecureWithACaFile, matchesSchannelBuild: false);
        var target = new ConnectTarget("localhost", 443, UseTls: true) { TrustsSystemStoreOnly = true, IgnoresInsecure = true };

        var chosen = (HandBuiltTlsProvider)TcpConnector.TrustedAs(target, provider);

        Assert.IsFalse(chosen.Options.Insecure);
        Assert.IsNull(chosen.Options.CaCertificateFile);
    }

    // ADR-1815: a tunnel's connector runs the handshake itself and asks the provider for the target's trust.
    [TestMethod]
    public void TrustedFor_ATargetIgnoringInsecure_GivesACheckingProviderOfTheSameKindAndItselfOtherwise()
    {
        var checking = new ConnectTarget("localhost", 443, UseTls: true) { IgnoresInsecure = true };
        var plain = new ConnectTarget("localhost", 443, UseTls: true);
        var sslStream = new SslStreamTlsProvider(InsecureWithACaFile, false);
        var handBuilt = NewHandBuilt(InsecureWithACaFile, false);

        AssertChecksTheServerWithTheGivenCas(((SslStreamTlsProvider)sslStream.TrustedFor(checking)).Options);
        AssertChecksTheServerWithTheGivenCas(((HandBuiltTlsProvider)handBuilt.TrustedFor(checking)).Options);
        Assert.AreSame(sslStream, sslStream.TrustedFor(plain));
        Assert.AreSame(handBuilt, handBuilt.TrustedFor(plain));
        ITlsProvider fixedTrust = new FakeTlsProvider();
        Assert.AreSame(fixedTrust, fixedTrust.TrustedFor(checking));
    }

    private static void AssertChecksTheServerWithTheGivenCas(TlsClientOptions options)
    {
        Assert.IsFalse(options.Insecure);
        Assert.IsFalse(options.ChecksHostNameWhenInsecure);
        Assert.AreEqual("ca.pem", options.CaCertificateFile);
        Assert.AreEqual("certs", options.CaCertificateDirectory);
        Assert.AreEqual("sha256//pin", options.PinnedPublicKey);
    }

    private static HandBuiltTlsProvider NewHandBuilt(TlsClientOptions options, bool matchesSchannelBuild) =>
        new(options, matchesSchannelBuild, TimeProvider.System, new FakeClientCertificateStore(), Curl.Tls.SystemTlsRandomSource.Instance);

    private static TcpConnector ConnectorOver(ITlsProvider tls) =>
        new(new FakeDnsResolver(IPAddress.Loopback), new FakeTcpDialer { DialOutcome = _ => new FakeConnection() }, tls, new ManualTimeProvider());

    private sealed class InsecureSwitchingTlsProvider : IHandshakeReportingTlsProvider, IInsecureIgnoringTlsProvider
    {
        public FakeTlsProvider Default { get; } = new();

        public FakeTlsProvider Checking { get; } = new();

        public TlsClientRoute Route => TlsClientRoute.SslStream;

        public string? RouteReason => null;

        public ITlsProvider WithInsecureIgnored() => Checking;

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
            Default.AuthenticateAsClientAsync(plaintext, targetHost, cancellationToken);

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(
            IConnection plaintext,
            string targetHost,
            ITransferEvents events,
            bool isProxy,
            IReadOnlyList<string> applicationProtocols,
            CancellationToken cancellationToken) =>
            Default.AuthenticateAsClientAsync(plaintext, targetHost, events, isProxy, applicationProtocols, cancellationToken);
    }
}
