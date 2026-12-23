using System.Net.Security;
using System.Security.Authentication;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// <see cref="SslStreamTlsProvider" /> without <c>--ciphers</c> and <c>--tls13-ciphers</c>: on Linux it offers
/// OpenSSL's default suites, as curl does, not .NET's shorter list (ADR-1802, STD-592).
/// </summary>
public sealed partial class SslStreamTlsProviderTests
{
    [TestMethod]
    public async Task AuthenticateAsClientAsync_WithNoCiphersOfferingOpenSslDefaults_SetsThePolicyOfOpenSslsDefaultSuites()
    {
        var factory = new RecordingCipherSuitesPolicyFactory();

        var policy = await PolicyOfferedAsync(OpenSslBuild, offersOpenSslDefaultSuites: true, factory);

        TlsCipherSuite[] expected = [.. OpenSslCipherSuites.DefaultTls13Suites, .. OpenSslCipherSuites.DefaultTls12Suites];
        Diagnostics.Assert("policy suites", string.Join(",", expected), string.Join(",", factory.Suites ?? []));
        CollectionAssert.AreEqual(expected, factory.Suites);
        CollectionAssert.IsSubsetOf(s_suitesOfTheFinding, factory.Suites);
        Assert.AreSame<object>(factory.Policy, policy);
    }

    [TestMethod]
    [DataRow(OpenSslBuild, false)]
    [DataRow(SchannelBuild, true)]
    public async Task AuthenticateAsClientAsync_WithNoCiphersNotOfferingOpenSslDefaults_LeavesThePlatformsList(
        bool matchesSchannelBuild,
        bool offersOpenSslDefaultSuites)
    {
        var factory = new RecordingCipherSuitesPolicyFactory();

        var policy = await PolicyOfferedAsync(matchesSchannelBuild, offersOpenSslDefaultSuites, factory);

        Diagnostics.Assert("policy", null, policy);
        Assert.IsNull(policy);
        Assert.IsNull(factory.Suites);
    }

    [TestMethod]
    public void WithInsecureIgnored_OfferingOpenSslDefaults_KeepsOfferingThem()
    {
        var provider = new SslStreamTlsProvider(new TlsClientOptions(Insecure: true), OpenSslBuild)
        {
            OffersOpenSslDefaultSuites = !OperatingSystem.IsLinux(),
        };

        var copy = (SslStreamTlsProvider)provider.WithInsecureIgnored();

        Diagnostics.Assert("offers OpenSSL's default suites", !OperatingSystem.IsLinux(), copy.OffersOpenSslDefaultSuites);
        Assert.AreEqual(!OperatingSystem.IsLinux(), copy.OffersOpenSslDefaultSuites);
    }

    [TestMethod]
    [DataRow(TlsCipherSuite.TLS_ECDHE_RSA_WITH_CHACHA20_POLY1305_SHA256)]
    [DataRow(TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_128_CBC_SHA)]
    [DataRow(TlsCipherSuite.TLS_RSA_WITH_AES_128_GCM_SHA256)]
    [DataRow(TlsCipherSuite.TLS_RSA_WITH_AES_256_CBC_SHA256)]
    [OSCondition(OperatingSystems.Linux)] // Only on Linux is .NET's own list shorter than the one curl offers there.
    public async Task AuthenticateAsClientAsync_WithNoCiphersToATls12ServerOfOneSuite_NegotiatesIt(TlsCipherSuite suite)
    {
        var negotiated = await NegotiateAsync(new TlsClientOptions(Insecure: true), SslProtocols.Tls12, [suite]);

        Diagnostics.Assert("negotiated suite", suite, negotiated);
        Assert.AreEqual(suite, negotiated);
    }

    // The suites STD-592 names that a server limited to one of them refused curl without -v.
    private static readonly TlsCipherSuite[] s_suitesOfTheFinding =
    [
        TlsCipherSuite.TLS_ECDHE_RSA_WITH_CHACHA20_POLY1305_SHA256,
        TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_128_CBC_SHA,
        TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_256_CBC_SHA,
        TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_128_CBC_SHA,
        TlsCipherSuite.TLS_RSA_WITH_AES_128_GCM_SHA256,
        TlsCipherSuite.TLS_RSA_WITH_AES_256_GCM_SHA384,
        TlsCipherSuite.TLS_RSA_WITH_AES_128_CBC_SHA256,
        TlsCipherSuite.TLS_RSA_WITH_AES_256_CBC_SHA256,
        TlsCipherSuite.TLS_RSA_WITH_AES_128_CBC_SHA,
        TlsCipherSuite.TLS_RSA_WITH_AES_256_CBC_SHA,
        TlsCipherSuite.TLS_DHE_RSA_WITH_AES_128_GCM_SHA256,
        TlsCipherSuite.TLS_DHE_RSA_WITH_AES_256_GCM_SHA384,
        TlsCipherSuite.TLS_DHE_RSA_WITH_CHACHA20_POLY1305_SHA256,
        TlsCipherSuite.TLS_DHE_RSA_WITH_AES_128_CBC_SHA256,
        TlsCipherSuite.TLS_DHE_RSA_WITH_AES_256_CBC_SHA256,
        TlsCipherSuite.TLS_DHE_RSA_WITH_AES_128_CBC_SHA,
        TlsCipherSuite.TLS_DHE_RSA_WITH_AES_256_CBC_SHA,
    ];

    // The policy the handshake options of a transfer without either cipher option hold.
    private async Task<CipherSuitesPolicy?> PolicyOfferedAsync(
        bool matchesSchannelBuild,
        bool offersOpenSslDefaultSuites,
        RecordingCipherSuitesPolicyFactory factory)
    {
        var options = new TlsClientOptions(Insecure: true);
        SslClientAuthenticationOptions? handshakeOptions = null;
        var provider = new SslStreamTlsProvider(options, matchesSchannelBuild)
        {
            CipherSuitesPolicyFactory = factory,
            OffersOpenSslDefaultSuites = offersOpenSslDefaultSuites,
            AuthenticateSslStreamAsClientAsync = (_, authenticationOptions, _) =>
            {
                handshakeOptions = authenticationOptions;
                throw new AuthenticationException("The test stops before the handshake.");
            },
        };
        var (client, _) = InMemoryDuplexStream.CreatePair();
        ArrangeOptions(options);
        Diagnostics.Arrange("offers OpenSSL's default suites", offersOpenSslDefaultSuites);

        var result = await provider.AuthenticateAsClientAsync(
            new StreamConnection(client, ServerEndPoint), CertificateHost, CancellationToken.None);

        ActResult(result);
        return handshakeOptions!.CipherSuitesPolicy;
    }
}
