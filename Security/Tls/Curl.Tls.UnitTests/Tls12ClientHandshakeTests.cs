using System.Security.Cryptography;
using Curl.Cryptography;
using Curl.Testing;
using static Curl.Tls.Tls12HandshakeDriver;

namespace Curl.Tls;

/// <summary>
/// Completes TLS 1.2, 1.1 and 1.0 handshakes against the in-memory server for every key
/// exchange and authentication, every bulk cipher family, every ECDHE group, the
/// ServerKeyExchange signature schemes, resumption by session ID and by ticket, ALPN, a
/// stapled OCSP response, the extended master secret, encrypt-then-MAC and client
/// certificates; each time the client's key block is the server's.
/// </summary>
[TestClass]
public sealed class Tls12ClientHandshakeTests
{
    private static readonly Tls12ClientSettings EverySuite = DefaultSettings with { CipherSuites = [.. Tls12CipherSuite.All.Select(suite => suite.Code)] };

    private static readonly Tls12ClientSettings EveryDsaScheme = EverySuite with
    {
        MinimumVersion = TlsProtocolVersion.Tls10,
        SignatureAlgorithms = [TlsSignatureScheme.DsaSha256, TlsSignatureScheme.DsaSha384, TlsSignatureScheme.DsaSha512, TlsSignatureScheme.DsaSha224, TlsSignatureScheme.DsaSha1],
    };

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow((ushort)0xc02b, "ecdsa")]
    [DataRow((ushort)0xc02f, "rsa")]
    [DataRow((ushort)0x009e, "rsa")]
    [DataRow((ushort)0x009c, "rsa")]
    [DataRow((ushort)0x00a6, "none")]
    [DataRow((ushort)0xc018, "none")]
    public void HandshakeCompletesForEachKeyExchangeAndAuthentication(int cipherSuite, string credential)
    {
        RecordingCertificateVerifier verifier = new();
        Tls12TestServer server = new(Credential(credential)) { CipherSuite = (ushort)cipherSuite };
        Tls12ClientHandshake client = Client(EverySuite, verifier);

        Tls12HandshakeOutput output = Run(client, server);

        AssertCompletesWithServerKeys(client, server, output);
        Assert.AreEqual(cipherSuite, client.CipherSuite!.Code);
        Assert.AreEqual(TlsProtocolVersion.Tls12, client.Version);
        Assert.IsFalse(client.IsResumed);
        Assert.HasCount(credential == "none" ? 0 : 1, verifier.Presented);
        Assert.HasCount(credential == "none" ? 0 : 1, client.ServerCertificates);
    }

    [TestMethod]
    [DataRow((ushort)0xc02c)]
    [DataRow((ushort)0xcca9)]
    [DataRow((ushort)0xc023)]
    [DataRow((ushort)0xc024)]
    [DataRow((ushort)0xc00a)]
    [DataRow((ushort)0xc072)]
    [DataRow((ushort)0xc05c)]
    [DataRow((ushort)0xc008)]
    [DataRow((ushort)0xc006)]
    public void HandshakeCompletesWithEachBulkCipherAndItsKeysProtectRecords(int cipherSuite)
    {
        Tls12TestServer server = new(TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256)) { CipherSuite = (ushort)cipherSuite };
        Tls12ClientHandshake client = Client(EverySuite);

        Tls12HandshakeOutput output = Run(client, server);

        AssertCompletesWithServerKeys(client, server, output);
        using Tls12RecordWriteState write = Tls12RecordWriteState.Create(client.RecordProtection!, client.KeyBlock!.ClientWrite, SystemTlsRandomSource.Instance);
        using Tls12RecordReadState read = Tls12RecordReadState.Create(client.RecordProtection!, server.KeyBlock.ClientWrite);
        byte[] record = write.Protect(TlsContentType.ApplicationData, "GET / HTTP/1.1"u8);
        byte[] recovered = read.Unprotect(TlsContentType.ApplicationData, record.AsSpan(5)).Value!;
        Diagnostics.Diff("application data round trip", "GET / HTTP/1.1"u8, recovered);
        CollectionAssert.AreEqual("GET / HTTP/1.1"u8.ToArray(), recovered);
    }

    [TestMethod]
    [DataRow(TlsProtocolVersion.Tls12, (ushort)0xc0ac, "ecdsa", DisplayName = "TLS_ECDHE_ECDSA_WITH_AES_128_CCM")]
    [DataRow(TlsProtocolVersion.Tls12, (ushort)0xc0af, "ecdsa", DisplayName = "TLS_ECDHE_ECDSA_WITH_AES_256_CCM_8")]
    [DataRow(TlsProtocolVersion.Tls12, (ushort)0xc0a0, "rsa", DisplayName = "TLS_RSA_WITH_AES_128_CCM_8")]
    [DataRow(TlsProtocolVersion.Tls12, (ushort)0xc09f, "rsa", DisplayName = "TLS_DHE_RSA_WITH_AES_256_CCM")]
    [DataRow(TlsProtocolVersion.Tls12, (ushort)0xc011, "rsa", DisplayName = "TLS_ECDHE_RSA_WITH_RC4_128_SHA")]
    [DataRow(TlsProtocolVersion.Tls11, (ushort)0x0004, "rsa", DisplayName = "TLS_RSA_WITH_RC4_128_MD5 in TLS 1.1")]
    [DataRow(TlsProtocolVersion.Tls10, (ushort)0xc016, "none", DisplayName = "TLS_ECDH_anon_WITH_RC4_128_SHA in TLS 1.0")]
    public void CcmCcm8AndRc4SuitesCompleteAndTheirKeysProtectRecords(TlsProtocolVersion version, int cipherSuite, string credential)
    {
        Tls12TestServer server = new(Credential(credential)) { Version = version, CipherSuite = (ushort)cipherSuite };
        Tls12ClientHandshake client = Client(EverySuite with { MinimumVersion = TlsProtocolVersion.Tls10 });

        Tls12HandshakeOutput output = Run(client, server);

        AssertCompletesWithServerKeys(client, server, output);
        Assert.AreEqual(cipherSuite, client.CipherSuite!.Code);
        Assert.AreEqual(version, client.Version);
        using Tls12RecordWriteState write = Tls12RecordWriteState.Create(client.RecordProtection!, client.KeyBlock!.ClientWrite, SystemTlsRandomSource.Instance);
        using Tls12RecordReadState read = Tls12RecordReadState.Create(client.RecordProtection!, server.KeyBlock.ClientWrite);
        byte[] record = write.Protect(TlsContentType.ApplicationData, "GET / HTTP/1.1"u8);
        byte[] recovered = read.Unprotect(TlsContentType.ApplicationData, record.AsSpan(5)).Value!;
        Diagnostics.Diff("application data round trip", "GET / HTTP/1.1"u8, recovered);
        CollectionAssert.AreEqual("GET / HTTP/1.1"u8.ToArray(), recovered);
    }

    [TestMethod]
    public void AClientCappedBelowTlsOneTwoLeavesOutTheSuitesThatNeedIt()
    {
        Tls12ClientHandshake client = Client(EverySuite with { MinimumVersion = TlsProtocolVersion.Tls10, MaximumVersion = TlsProtocolVersion.Tls11, CipherSuites = [0xc0ac, 0xc0a0, 0xc02b, 0xc011, Tls12CipherSuite.EmptyRenegotiationInfoScsv] });

        ClientHello decoded = ClientHello.Decode(Body(client.Start().MessagesToSend[0])).Value;
        Diagnostics.Act("offered suites", Hex(decoded.CipherSuites.ToArray()));

        Diagnostics.Assert("offered suites", Hex([0xc011, Tls12CipherSuite.EmptyRenegotiationInfoScsv]), Hex(decoded.CipherSuites.ToArray()));
        CollectionAssert.AreEqual(new ushort[] { 0xc011, Tls12CipherSuite.EmptyRenegotiationInfoScsv }, decoded.CipherSuites.ToArray());
    }

    [TestMethod]
    [DataRow(TlsProtocolVersion.Tls12, (ushort)0x00a2)]
    [DataRow(TlsProtocolVersion.Tls11, (ushort)0x0032)]
    [DataRow(TlsProtocolVersion.Tls10, (ushort)0x0032)]
    public void DheDssCompletesAtEachVersionAndItsKeysProtectRecords(TlsProtocolVersion version, int cipherSuite)
    {
        RecordingCertificateVerifier verifier = new();
        Tls12TestServer server = new(TestServerCredential.Dsa(TlsSignatureScheme.DsaSha256)) { Version = version, CipherSuite = (ushort)cipherSuite };
        Tls12ClientHandshake client = Client(EveryDsaScheme, verifier);

        Tls12HandshakeOutput output = Run(client, server);

        AssertCompletesWithServerKeys(client, server, output);
        Assert.AreEqual(version, client.Version);
        Assert.AreEqual(Tls12Authentication.Dss, client.CipherSuite!.Authentication);
        Assert.HasCount(1, verifier.Presented);
        using Tls12RecordWriteState write = Tls12RecordWriteState.Create(client.RecordProtection!, client.KeyBlock!.ClientWrite, SystemTlsRandomSource.Instance, insertEmptyFragment: false);
        using Tls12RecordReadState read = Tls12RecordReadState.Create(client.RecordProtection!, server.KeyBlock.ClientWrite);
        byte[] record = write.Protect(TlsContentType.ApplicationData, "GET / HTTP/1.1"u8);
        byte[] recovered = read.Unprotect(TlsContentType.ApplicationData, record.AsSpan(5)).Value!;
        Diagnostics.Diff("application data round trip", "GET / HTTP/1.1"u8, recovered);
        CollectionAssert.AreEqual("GET / HTTP/1.1"u8.ToArray(), recovered);
    }

    [TestMethod]
    [DataRow(TlsSignatureScheme.DsaSha1)]
    [DataRow(TlsSignatureScheme.DsaSha224)]
    [DataRow(TlsSignatureScheme.DsaSha256)]
    [DataRow(TlsSignatureScheme.DsaSha384)]
    [DataRow(TlsSignatureScheme.DsaSha512)]
    public void DheDssServerKeyExchangeVerifiesWithEachDsaScheme(int scheme)
    {
        Tls12TestServer server = new(TestServerCredential.Dsa((ushort)scheme)) { CipherSuite = 0x00a3 };
        Tls12ClientHandshake client = Client(EveryDsaScheme);

        AssertCompletesWithServerKeys(client, server, Run(client, server));
    }

    [TestMethod]
    [DataRow(TlsNamedGroup.X25519)]
    [DataRow(TlsNamedGroup.Secp256r1)]
    [DataRow(TlsNamedGroup.Secp384r1)]
    [DataRow(TlsNamedGroup.Secp521r1)]
    public void HandshakeCompletesOnEachEcdheGroup(int group)
    {
        Tls12TestServer server = new(TestServerCredential.Rsa(TlsSignatureScheme.RsaPkcs1Sha256)) { CipherSuite = 0xc02f, EcdheGroup = (ushort)group };
        Tls12ClientHandshake client = Client();

        Tls12HandshakeOutput output = Run(client, server);

        AssertCompletesWithServerKeys(client, server, output);
        Assert.AreEqual<ushort?>((ushort)group, client.NegotiatedGroup);
    }

    [TestMethod]
    [DataRow(TlsNamedGroup.X448)]
    [DataRow(TlsNamedGroup.BrainpoolP256r1)]
    [DataRow(TlsNamedGroup.BrainpoolP384r1)]
    [DataRow(TlsNamedGroup.BrainpoolP512r1)]
    public void HandshakeCompletesOnX448AndEachBrainpoolCurveAndItsKeysProtectRecordsBothWays(int group)
    {
        Tls12TestServer server = new(TestServerCredential.Rsa(TlsSignatureScheme.RsaPkcs1Sha256)) { CipherSuite = 0xc02f, EcdheGroup = (ushort)group };
        Tls12ClientHandshake client = Client(DefaultSettings with { SupportedGroups = [TlsNamedGroup.X25519, (ushort)group] });

        Tls12HandshakeOutput output = Run(client, server);

        AssertCompletesWithServerKeys(client, server, output);
        Assert.AreEqual<ushort?>((ushort)group, client.NegotiatedGroup);
        AssertProtects(client.RecordProtection!, client.KeyBlock!.ClientWrite, server.KeyBlock.ClientWrite, "GET / HTTP/1.1"u8);
        AssertProtects(server.RecordProtection, server.KeyBlock.ServerWrite, client.KeyBlock.ServerWrite, "HTTP/1.1 200 OK"u8);
    }

    [TestMethod]
    [DataRow(TlsProtocolVersion.Tls12, "brainpoolP256r1", TlsSignatureScheme.EcdsaSecp256r1Sha256, (ushort)0xc02b)]
    [DataRow(TlsProtocolVersion.Tls12, "brainpoolP256r1", TlsSignatureScheme.EcdsaSha1, (ushort)0xc02b)]
    [DataRow(TlsProtocolVersion.Tls12, "brainpoolP384r1", TlsSignatureScheme.EcdsaSecp384r1Sha384, (ushort)0xc02c)]
    [DataRow(TlsProtocolVersion.Tls12, "brainpoolP512r1", TlsSignatureScheme.EcdsaSecp521r1Sha512, (ushort)0xc02c)]
    [DataRow(TlsProtocolVersion.Tls11, "brainpoolP256r1", (ushort)0, (ushort)0xc009)]
    [DataRow(TlsProtocolVersion.Tls10, "brainpoolP256r1", (ushort)0, (ushort)0xc00a)]
    public void ABrainpoolEcdsaServerKeyExchangeVerifiesOnAnEcdheEcdsaSuite(TlsProtocolVersion version, string credential, int scheme, int cipherSuite)
    {
        Tls12TestServer server = new(Credential(credential)) { Version = version, CipherSuite = (ushort)cipherSuite, SignatureScheme = scheme == 0 ? null : (ushort)scheme };
        Tls12ClientHandshake client = Client(EverySuite with { MinimumVersion = TlsProtocolVersion.Tls10 });

        Tls12HandshakeOutput output = Run(client, server);

        AssertCompletesWithServerKeys(client, server, output);
        Assert.AreEqual(version, client.Version);
    }

    [TestMethod]
    [DataRow("ecdsa256", TlsSignatureScheme.EcdsaSecp256r1Sha256, (ushort)0xc02b, TlsNamedGroup.Secp256r1, false)]
    [DataRow("ecdsa384", TlsSignatureScheme.EcdsaSecp384r1Sha384, (ushort)0xc02c, TlsNamedGroup.Secp384r1, false)]
    [DataRow("ecdsa384", TlsSignatureScheme.EcdsaSecp384r1Sha384, (ushort)0xc02b, TlsNamedGroup.Secp256r1, true)]
    [DataRow("ecdsa256", TlsSignatureScheme.EcdsaSecp256r1Sha256, (ushort)0xc02b, TlsNamedGroup.Secp384r1, true)]
    [DataRow("ecdsa256", TlsSignatureScheme.EcdsaSecp256r1Sha256, (ushort)0xc02c, TlsNamedGroup.Secp256r1, true)]
    public void UnderSuiteBEachSuiteHoldsTheServersKeyAndShareToItsCurve(string credential, int scheme, int cipherSuite, int group, bool refused)
    {
        // curl 8.24.0 on OpenSSL 3.5.10 with --ciphers SUITEB128: exit 35, "wrong curve" (measured, BL-7541).
        Tls12TestServer server = new(Credential(credential)) { CipherSuite = (ushort)cipherSuite, EcdheGroup = (ushort)group, SignatureScheme = (ushort)scheme };
        Tls12ClientHandshake client = Client(EverySuite with { HoldsCurvesToSuiteB = true });

        Tls12HandshakeOutput output = Run(client, server);

        Assert.AreEqual(refused ? TlsAlertDescription.IllegalParameter : null, output.Failure?.Alert);
        Assert.AreEqual(refused ? TlsReadFault.WrongCurve : null, output.Failure?.ReadFault);
    }

    [TestMethod]
    public void DheTakesTheServersGroupAndReportsNoNamedGroup()
    {
        Tls12TestServer server = new(TestServerCredential.Rsa(TlsSignatureScheme.RsaPkcs1Sha256)) { CipherSuite = 0x009f, DheGroup = FiniteFieldDiffieHellmanGroup.Group14 };
        Tls12ClientHandshake client = Client();

        Tls12HandshakeOutput output = Run(client, server);

        AssertCompletesWithServerKeys(client, server, output);
        Assert.IsNull(client.NegotiatedGroup);
    }

    [TestMethod]
    [DataRow("ecdsa384", TlsSignatureScheme.EcdsaSecp384r1Sha384, (ushort)0xc02b)]
    [DataRow("ecdsa256", TlsSignatureScheme.EcdsaSecp384r1Sha384, (ushort)0xc02b)]
    [DataRow("ecdsa256", TlsSignatureScheme.EcdsaSha1, (ushort)0xc02b)]
    [DataRow("ed25519", TlsSignatureScheme.Ed25519, (ushort)0xc02b)]
    [DataRow("rsa", TlsSignatureScheme.RsaPkcs1Sha1, (ushort)0xc02f)]
    [DataRow("rsa", TlsSignatureScheme.RsaPkcs1Sha384, (ushort)0xc02f)]
    [DataRow("rsa", TlsSignatureScheme.RsaPkcs1Sha512, (ushort)0xc02f)]
    [DataRow("rsa", TlsSignatureScheme.RsaPssRsaeSha256, (ushort)0x009e)]
    public void ServerKeyExchangeVerifiesWithEachSignatureScheme(string credential, int scheme, int cipherSuite)
    {
        Tls12TestServer server = new(Credential(credential)) { CipherSuite = (ushort)cipherSuite, SignatureScheme = (ushort)scheme };
        Tls12ClientHandshake client = Client();

        AssertCompletesWithServerKeys(client, server, Run(client, server));
    }

    [TestMethod]
    [DataRow("ecdsa256", TlsSignatureScheme.EcdsaSha224, (ushort)0xc02b)]
    [DataRow("brainpoolP256r1", TlsSignatureScheme.EcdsaSha224, (ushort)0xc02b)]
    [DataRow("rsa", TlsSignatureScheme.RsaPkcs1Sha224, (ushort)0xc02f)]
    [DataRow("ed448", TlsSignatureScheme.Ed448, (ushort)0xc02b)]
    [DataRow("rsa-pss", TlsSignatureScheme.RsaPssPssSha256, (ushort)0xc02f)]
    [DataRow("rsa-pss", TlsSignatureScheme.RsaPssPssSha512, (ushort)0x009e)]
    public void ServerKeyExchangeVerifiesWithTheSchemesNotOfferedByDefaultWhenOffered(string credential, int scheme, int cipherSuite)
    {
        Tls12TestServer server = new(Credential(credential)) { CipherSuite = (ushort)cipherSuite, SignatureScheme = (ushort)scheme };
        Tls12ClientHandshake client = Client(DefaultSettings with { SignatureAlgorithms = [(ushort)scheme] });

        AssertCompletesWithServerKeys(client, server, Run(client, server));
    }

    // Windows' ClientMinKeyBitLength sets the length, for an RSA key exchange alone (BL-7590).
    [TestMethod]
    [DataRow((ushort)0x009c, 1024, true)]
    [DataRow((ushort)0x009c, 16385, false)]
    [DataRow((ushort)0xc02f, 16385, true)]
    public void AnRsaKeyExchangeWithAKeyShorterThanTheMinimumIsRefused(int cipherSuite, int minimumBits, bool completes)
    {
        Tls12TestServer server = new(Credential("rsa")) { CipherSuite = (ushort)cipherSuite };

        Tls12HandshakeOutput output = Run(Client(EverySuite with { MinimumRsaKeyExchangeBits = minimumBits }), server);

        Assert.AreEqual(completes, output.IsComplete);
        Assert.AreEqual(completes ? null : TlsAlertDescription.BadCertificate, output.Failure?.Alert);
    }

    // An id-RSASSA-PSS key signs only, so a server that picks an RSA key exchange with one is refused.
    [TestMethod]
    public void AnRsaPssCertificateOnAnRsaKeyExchangeSuiteIsRefused()
    {
        Tls12TestServer server = new(Credential("rsa-pss")) { CipherSuite = 0x009c };
        Tls12ClientHandshake client = Client(EverySuite);

        Tls12HandshakeOutput output = Run(client, server);

        Assert.IsFalse(output.IsComplete);
        Assert.AreEqual(TlsAlertDescription.BadCertificate, output.Failure!.Alert);
    }

    [TestMethod]
    [DataRow(TlsProtocolVersion.Tls10, (ushort)0xc013, "rsa")]
    [DataRow(TlsProtocolVersion.Tls10, (ushort)0x002f, "rsa")]
    [DataRow(TlsProtocolVersion.Tls11, (ushort)0xc009, "ecdsa")]
    [DataRow(TlsProtocolVersion.Tls11, (ushort)0x0033, "rsa")]
    [DataRow(TlsProtocolVersion.Tls10, (ushort)0x0034, "none")]
    public void TlsOneZeroAndOneOneCompleteWhenTheRangeAllowsThem(TlsProtocolVersion version, int cipherSuite, string credential)
    {
        Tls12TestServer server = new(Credential(credential)) { Version = version, CipherSuite = (ushort)cipherSuite };
        Tls12ClientHandshake client = Client(EverySuite with { MinimumVersion = TlsProtocolVersion.Tls10 });

        Tls12HandshakeOutput output = Run(client, server);

        AssertCompletesWithServerKeys(client, server, output);
        Assert.AreEqual(version, client.Version);
        Assert.AreEqual(version, client.Session!.Version);
    }

    [TestMethod]
    public void AClientCappedAtTlsOneOneOffersItAndNoSignatureAlgorithms()
    {
        Tls12TestServer server = new(TestServerCredential.Rsa(TlsSignatureScheme.RsaPkcs1Sha256)) { Version = TlsProtocolVersion.Tls11, CipherSuite = 0xc014 };
        Tls12ClientHandshake client = Client(DefaultSettings with { MinimumVersion = TlsProtocolVersion.Tls11, MaximumVersion = TlsProtocolVersion.Tls11 });

        Diagnostics.Arrange("server", Describe(server));

        Tls12HandshakeOutput hello = client.Start();
        Tls12HandshakeOutput clientFlight;
        using (Diagnostics.Phase("server's first flight and the client's answer"))
        {
            clientFlight = Deliver(client, server.Answer(hello.MessagesToSend[0].Bytes));
        }

        Tls12HandshakeOutput output;
        using (Diagnostics.Phase("server's final flight"))
        {
            output = Deliver(client, server.ReceiveClientFlight(clientFlight.MessagesToSend));
        }

        Diagnostics.Act("handshake", Describe(client, output));

        ClientHello decoded = ClientHello.Decode(Body(hello.MessagesToSend[0])).Value;
        Diagnostics.Act("hello extensions", Extensions(decoded));
        Diagnostics.Assert("hello legacy version", "0x0302", $"0x{decoded.LegacyVersion:x4}");
        Assert.AreEqual((ushort)0x0302, decoded.LegacyVersion);
        Assert.IsFalse(decoded.Extensions.Any(extension => extension.Type == TlsExtensionType.SignatureAlgorithms));
        AssertCompletesWithServerKeys(client, server, output);
    }

    [TestMethod]
    public void ADowngradeSentinelIsIgnoredWhenTheClientDoesNotOfferTlsOneTwo()
    {
        Tls12TestServer server = new(TestServerCredential.Rsa(TlsSignatureScheme.RsaPkcs1Sha256)) { Version = TlsProtocolVersion.Tls11, CipherSuite = 0xc014, SendDowngradeSentinel = true };
        Tls12ClientHandshake client = Client(DefaultSettings with { MinimumVersion = TlsProtocolVersion.Tls10, MaximumVersion = TlsProtocolVersion.Tls11 });

        AssertCompletesWithServerKeys(client, server, Run(client, server));
    }

    [TestMethod]
    public void TheClientHelloCarriesTheExtensionsInOpenSslsOrder()
    {
        Tls12ClientHandshake client = Client(DefaultSettings with { ApplicationProtocols = ["h2"], RequestOcspStatus = true });

        ClientHello hello = ClientHello.Decode(Body(client.Start().MessagesToSend[0])).Value;
        Diagnostics.Act("hello extensions", Extensions(hello));

        Diagnostics.Assert("extension count", 10, hello.Extensions.Count);
        Diagnostics.Assert("legacy version", "0x0303", $"0x{hello.LegacyVersion:x4}");
        CollectionAssert.AreEqual(
            new[]
            {
                TlsExtensionType.RenegotiationInfo, TlsExtensionType.ServerName, TlsExtensionType.EcPointFormats, TlsExtensionType.SupportedGroups,
                TlsExtensionType.SessionTicket, TlsExtensionType.StatusRequest, TlsExtensionType.ApplicationLayerProtocolNegotiation,
                TlsExtensionType.EncryptThenMac, TlsExtensionType.ExtendedMasterSecret, TlsExtensionType.SignatureAlgorithms,
            },
            hello.Extensions.Select(extension => extension.Type).ToArray());
        Assert.IsEmpty(hello.LegacySessionId);
        Assert.AreEqual((ushort)0x0303, hello.LegacyVersion);
        CollectionAssert.AreEqual(new byte[] { 0 }, hello.LegacyCompressionMethods);
    }

    [TestMethod]
    public void AMinimalClientHelloLeavesOutEveryOptionalExtension()
    {
        Tls12ClientHandshake client = Client(new Tls12ClientSettings { OfferSessionTicket = false, OfferEncryptThenMac = false, OfferExtendedMasterSecret = false });

        ClientHello hello = ClientHello.Decode(Body(client.Start().MessagesToSend[0])).Value;
        Diagnostics.Act("hello extensions", Extensions(hello));

        Diagnostics.Assert("extension count", 4, hello.Extensions.Count);
        CollectionAssert.AreEqual(
            new[] { TlsExtensionType.RenegotiationInfo, TlsExtensionType.EcPointFormats, TlsExtensionType.SupportedGroups, TlsExtensionType.SignatureAlgorithms },
            hello.Extensions.Select(extension => extension.Type).ToArray());
    }

    // OpenSSL pads a hello of 256 to 511 bytes to 512, padding last (measured, BL-1156).
    [TestMethod]
    [DataRow(true, 10, false)]
    [DataRow(true, 120, true)]
    [DataRow(true, 400, false)]
    [DataRow(false, 120, false)]
    public void PadHelloPadsOnlyAHelloOf256To511Bytes(bool padHello, int serverNameLength, bool padded)
    {
        Tls12ClientHandshake client = Client(DefaultSettings with { PadHello = padHello, ServerName = new string('a', serverNameLength) });

        ClientHello hello = ClientHello.Decode(Body(client.Start().MessagesToSend[0])).Value;
        Diagnostics.Act("hello", $"{hello.Encode().Length} bytes, last extension {hello.Extensions[^1].Type}");

        Diagnostics.Assert("padded to 512 bytes", padded, hello.Extensions[^1].Type == TlsExtensionType.Padding && hello.Encode().Length == 512);
        Assert.AreEqual(padded, hello.Extensions[^1].Type == TlsExtensionType.Padding);
        Assert.AreEqual(padded, hello.Encode().Length == 512);
    }

    // OpenSSL leaves out both group extensions when there is no group (measured, BL-1094).
    [TestMethod]
    public void AClientHelloWithNoGroupLeavesOutThePointFormatsAndTheGroups()
    {
        Tls12ClientHandshake client = Client(DefaultSettings with { SupportedGroups = [], OfferSessionTicket = false });

        ClientHello hello = ClientHello.Decode(Body(client.Start().MessagesToSend[0])).Value;
        Diagnostics.Act("hello extensions", Extensions(hello));

        Diagnostics.Assert("extension count", 5, hello.Extensions.Count);
        CollectionAssert.AreEqual(
            new[] { TlsExtensionType.RenegotiationInfo, TlsExtensionType.ServerName, TlsExtensionType.EncryptThenMac, TlsExtensionType.ExtendedMasterSecret, TlsExtensionType.SignatureAlgorithms },
            hello.Extensions.Select(extension => extension.Type).ToArray());
    }

    [TestMethod]
    public void TheRenegotiationSignalingSuiteMayBeOffered()
    {
        Tls12TestServer server = new(TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256));
        Tls12ClientHandshake client = Client(DefaultSettings with { CipherSuites = [0xc02b, Tls12CipherSuite.EmptyRenegotiationInfoScsv] });

        AssertCompletesWithServerKeys(client, server, Run(client, server));
    }

    [TestMethod]
    public void AResumptionBySessionIdIsAnAbbreviatedHandshakeWithTheSameMasterSecret()
    {
        Tls12TestServer server = new(TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256));
        Tls12ClientHandshake first = Client(DefaultSettings with { OfferSessionTicket = false });
        Run(first, server);
        Tls12Session session = first.Session!;
        Tls12ClientHandshake second = Client(DefaultSettings with { OfferSessionTicket = false, SessionToResume = session });

        Tls12HandshakeOutput output = Run(second, server);

        AssertCompletesWithServerKeys(second, server, output);
        Assert.IsTrue(second.IsResumed);
        Assert.IsTrue(second.ExtendedMasterSecret);
        Assert.IsEmpty(second.ServerCertificates);
        CollectionAssert.AreEqual(session.SessionId, second.Session!.SessionId);
        CollectionAssert.AreEqual(session.MasterSecret, second.Session.MasterSecret);
        Assert.IsNull(second.Session.Ticket);
        Assert.AreEqual(0u, second.Session.TicketLifetimeHint);
        Assert.AreEqual(Tls12OutgoingMessage.ChangeCipherSpec, output.MessagesToSend[0]);
        Assert.AreEqual(HandshakeType.Finished, (HandshakeType)output.MessagesToSend[1].Bytes[0]);
    }

    [TestMethod]
    public void AResumptionByTicketOffersARandomSessionIdAndTakesTheNewTicket()
    {
        Tls12TestServer server = new(TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256)) { IssueTicket = true };
        Tls12ClientHandshake first = Client();
        Run(first, server);
        Tls12Session session = first.Session!;
        Tls12ClientHandshake second = Client(DefaultSettings with { SessionToResume = session });

        Tls12HandshakeOutput output = Run(second, server);

        AssertCompletesWithServerKeys(second, server, output);
        Assert.IsNotNull(session.Ticket);
        Assert.AreEqual(7200u, session.TicketLifetimeHint);
        Assert.IsTrue(second.IsResumed);
        Assert.HasCount(32, second.Session!.SessionId);
        CollectionAssert.AreNotEqual(session.Ticket, second.Session.Ticket);
    }

    [TestMethod]
    public void AResumptionByTicketWithoutANewTicketKeepsTheOldOne()
    {
        Tls12TestSessionCache sessions = new();
        TestServerCredential credential = TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256);
        Tls12ClientHandshake first = Client();
        Run(first, new Tls12TestServer(credential) { IssueTicket = true, Sessions = sessions });
        Tls12ClientHandshake second = Client(DefaultSettings with { SessionToResume = first.Session });
        Tls12TestServer server = new(credential) { Sessions = sessions };

        Tls12HandshakeOutput output = Run(second, server);

        AssertCompletesWithServerKeys(second, server, output);
        Assert.IsTrue(second.IsResumed);
        CollectionAssert.AreEqual(first.Session!.Ticket, second.Session!.Ticket);
        Assert.AreEqual(7200u, second.Session.TicketLifetimeHint);
    }

    // RFC 5077 section 3.3: an empty ticket means the server gives none, so OpenSSL ignores it (BL-7291).
    [TestMethod]
    public void AnEmptyTicketLeavesTheSessionToBeResumedByItsId()
    {
        Tls12TestServer server = new(TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256)) { IssueTicket = true, TicketIsEmpty = true };
        Tls12ClientHandshake first = Client();
        Run(first, server);
        Tls12ClientHandshake second = Client(DefaultSettings with { SessionToResume = first.Session });

        Tls12HandshakeOutput output = Run(second, server);

        AssertCompletesWithServerKeys(second, server, output);
        Assert.IsNull(first.Session!.Ticket);
        Assert.AreEqual(0u, first.Session.TicketLifetimeHint);
        Assert.IsTrue(second.IsResumed);
    }

    [TestMethod]
    public void AResumptionByTicketAnsweredWithAnEmptyTicketKeepsTheOldOne()
    {
        Tls12TestSessionCache sessions = new();
        TestServerCredential credential = TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256);
        Tls12ClientHandshake first = Client();
        Run(first, new Tls12TestServer(credential) { IssueTicket = true, Sessions = sessions });
        Tls12ClientHandshake second = Client(DefaultSettings with { SessionToResume = first.Session });

        Run(second, new Tls12TestServer(credential) { IssueTicket = true, TicketIsEmpty = true, Sessions = sessions });

        Assert.IsTrue(second.IsResumed);
        Assert.IsNotEmpty(first.Session!.Ticket!);
        CollectionAssert.AreEqual(first.Session.Ticket, second.Session!.Ticket);
    }

    [TestMethod]
    public void AServerThatDoesNotKnowTheSessionRunsAFullHandshake()
    {
        TestServerCredential credential = TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256);
        Tls12ClientHandshake first = Client(DefaultSettings with { OfferSessionTicket = false });
        Run(first, new Tls12TestServer(credential));
        Tls12ClientHandshake second = Client(DefaultSettings with { OfferSessionTicket = false, SessionToResume = first.Session });
        Tls12TestServer server = new(credential);

        Tls12HandshakeOutput output = Run(second, server);

        AssertCompletesWithServerKeys(second, server, output);
        Assert.IsFalse(second.IsResumed);
        CollectionAssert.AreNotEqual(first.Session!.SessionId, second.Session!.SessionId);
    }

    [TestMethod]
    public void ASessionWithNeitherIdNorTicketCannotBeResumed()
    {
        Tls12TestServer server = new(TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256));
        Tls12Session session = new(TlsProtocolVersion.Tls12, 0xc02b, [], null, 0, new byte[48], true);
        Tls12ClientHandshake client = Client(DefaultSettings with { SessionToResume = session });

        Tls12HandshakeOutput output = Run(client, server);

        AssertCompletesWithServerKeys(client, server, output);
        Assert.IsFalse(client.IsResumed);
    }

    [TestMethod]
    public void TheServersApplicationProtocolIsReported()
    {
        Tls12TestServer server = new(TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256)) { ApplicationProtocol = "http/1.1" };
        Tls12ClientHandshake client = Client(DefaultSettings with { ApplicationProtocols = ["h2", "http/1.1"] });

        AssertCompletesWithServerKeys(client, server, Run(client, server));
        Assert.AreEqual("http/1.1", client.ApplicationProtocol);
    }

    [TestMethod]
    public void AStapledOcspResponseGoesToTheVerifierWithTheChain()
    {
        RecordingCertificateVerifier verifier = new();
        using OcspTestPki pki = new();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        byte[] ocspResponse = pki.Response(now).Build();
        Tls12TestServer server = new(pki.LeafCredential) { OcspResponse = ocspResponse, IssuerCertificates = [pki.Ca.RawData] };
        Tls12ClientHandshake client = Client(DefaultSettings with { RequestOcspStatus = true, TimeProvider = new FixedTimeProvider(now) }, verifier);

        AssertCompletesWithServerKeys(client, server, Run(client, server));
        CollectionAssert.AreEqual(ocspResponse, client.OcspResponse);
        CollectionAssert.AreEqual(ocspResponse, verifier.Presented[0].OcspResponse);
        Assert.AreEqual("localhost", verifier.Presented[0].HostName);
        Assert.AreEqual(new OcspStapleOutcome(OcspStapleStatus.Good), client.CertificateStatus);
    }

    [TestMethod]
    public void AServerThatPromisesButOmitsTheCertificateStatusReachesTheStatusCheckWithNoResponse()
    {
        RecordingCertificateVerifier verifier = new();
        Tls12TestServer server = new(TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256)) { OcspResponse = [1], OmitCertificateStatus = true };
        Tls12ClientHandshake client = Client(DefaultSettings with { RequestOcspStatus = true }, verifier);

        Tls12HandshakeOutput output = Run(client, server);

        Diagnostics.Assert("certificate status rejection", new OcspStapleOutcome(OcspStapleStatus.NoResponse), output.Failure?.CertificateStatusRejection);
        Assert.IsNull(client.OcspResponse);
        Assert.IsNull(verifier.Presented[0].OcspResponse);
        Assert.AreEqual(new OcspStapleOutcome(OcspStapleStatus.NoResponse), output.Failure!.CertificateStatusRejection);
    }

    [TestMethod]
    public void WithoutTheExtendedMasterSecretTheClassicMasterSecretIsUsed()
    {
        Tls12TestServer server = new(TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256)) { EchoExtendedMasterSecret = false };
        Tls12ClientHandshake client = Client();

        AssertCompletesWithServerKeys(client, server, Run(client, server));
        Assert.IsFalse(client.ExtendedMasterSecret);
        Assert.IsFalse(client.Session!.ExtendedMasterSecret);
    }

    [TestMethod]
    [DataRow((ushort)0xc023, true, true)]
    [DataRow((ushort)0xc02b, true, false)]
    [DataRow((ushort)0xc023, false, false)]
    public void EncryptThenMacAppliesToCbcSuitesTheServerAgreedItFor(int cipherSuite, bool echoed, bool expected)
    {
        Tls12TestServer server = new(TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256))
        {
            CipherSuite = (ushort)cipherSuite,
            EchoEncryptThenMac = echoed,
        };
        Tls12ClientHandshake client = Client(EverySuite);

        AssertCompletesWithServerKeys(client, server, Run(client, server));
        Assert.AreEqual(expected, client.RecordProtection!.EncryptThenMac);
    }

    [TestMethod]
    [DataRow("ecdsa", TlsSignatureScheme.EcdsaSecp256r1Sha256)]
    [DataRow("rsa", TlsSignatureScheme.RsaPkcs1Sha256)]
    public void AClientCertificateIsSentAndSignedWhenRequested(string credential, int expectedScheme)
    {
        TestServerCredential clientCredential = Credential(credential);
        Tls12TestServer server = new(TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256))
        {
            RequestClientCertificate = true,
            ClientCertificateSchemes = [TlsSignatureScheme.RsaPssPssSha256, (ushort)expectedScheme],
        };
        Tls12ClientHandshake client = Client(DefaultSettings with { ClientCertificate = new TlsClientCertificate([clientCredential.Certificate], clientCredential.SigningKey) });

        Tls12HandshakeOutput output = Run(client, server);

        AssertCompletesWithServerKeys(client, server, output);
        Assert.IsTrue(client.ClientCertificateRequested);
        Assert.IsTrue(client.ClientCertificateSent);
        CollectionAssert.AreEqual(clientCredential.Certificate, server.ClientCertificates[0]);
        Assert.AreEqual((ushort)expectedScheme, Tls12CertificateVerify.Decode(Body(output.MessagesToSend[2]), true).Value.SignatureAlgorithm);
    }

    [TestMethod]
    public void ARequestedCertificateWhoseChainIsRefusedEndsTheHandshakeWithInternalErrorAndSendsNothing()
    {
        TestServerCredential clientCredential = Credential("ecdsa");
        Tls12TestServer server = new(TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256)) { RequestClientCertificate = true };
        Tls12ClientHandshake client = Client(DefaultSettings with { ClientCertificate = new TlsClientCertificate([clientCredential.Certificate], clientCredential.SigningKey) { IsChainRefused = true } });

        Tls12HandshakeOutput output = Run(client, server);

        Assert.IsFalse(output.IsComplete);
        Assert.AreEqual(TlsAlertDescription.InternalError, output.Failure!.Alert);
        Assert.IsTrue(output.Failure.ClientCertificateChainRefused);
        Assert.IsFalse(client.ClientCertificateSent);
        Assert.IsEmpty(output.MessagesToSend);
    }

    [TestMethod]
    public void TheChooserIsGivenTheRequestedAuthoritiesAndItsCertificateIsSentAndSigned()
    {
        TestServerCredential clientCredential = Credential("ecdsa");
        byte[][] authorities = [[0x30, 0x00], [0x30, 0x01, 0x05]];
        Tls12TestServer server = new(TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256))
        {
            RequestClientCertificate = true,
            CertificateAuthorities = authorities,
        };
        IReadOnlyList<byte[]>? given = null;
        Tls12ClientHandshake client = Client(DefaultSettings with
        {
            ClientCertificateChooser = requested =>
            {
                given = requested;
                return new TlsClientCertificate([clientCredential.Certificate], clientCredential.SigningKey);
            },
        });

        Tls12HandshakeOutput output = Run(client, server);

        // The server has already checked the CertificateVerify against the chosen certificate's key.
        AssertCompletesWithServerKeys(client, server, output);
        Assert.IsTrue(client.ClientCertificateSent);
        CollectionAssert.AreEqual(clientCredential.Certificate, server.ClientCertificates[0]);
        Assert.IsNotNull(given);
        Assert.HasCount(2, given);
        CollectionAssert.AreEqual(authorities[1], given[1]);
    }

    [TestMethod]
    public void AChooserThatChoosesNothingSendsAnEmptyCertificateInPlaceOfTheFixedOne()
    {
        TestServerCredential clientCredential = Credential("ecdsa");
        Tls12TestServer server = new(TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256)) { RequestClientCertificate = true };
        Tls12ClientHandshake client = Client(DefaultSettings with
        {
            ClientCertificate = new TlsClientCertificate([clientCredential.Certificate], clientCredential.SigningKey),
            ClientCertificateChooser = _ => null,
        });

        AssertCompletesWithServerKeys(client, server, Run(client, server));
        Assert.IsTrue(client.ClientCertificateRequested);
        Assert.IsFalse(client.ClientCertificateSent);
        Assert.IsEmpty(server.ClientCertificates);
    }

    [TestMethod]
    public void AnEd448ClientCertificateSignsTheCertificateVerifyWithEd448()
    {
        TestServerCredential clientCredential = Credential("ed448");
        Tls12TestServer server = new(TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256))
        {
            RequestClientCertificate = true,
            ClientCertificateSchemes = [TlsSignatureScheme.Ed25519, TlsSignatureScheme.Ed448],
        };
        Tls12ClientHandshake client = Client(DefaultSettings with
        {
            SignatureAlgorithms = [TlsSignatureScheme.EcdsaSecp256r1Sha256, TlsSignatureScheme.Ed448],
            ClientCertificate = new TlsClientCertificate([clientCredential.Certificate], clientCredential.SigningKey),
        });

        Tls12HandshakeOutput output = Run(client, server);

        // The server has already checked the CertificateVerify against the certificate's Ed448 key.
        AssertCompletesWithServerKeys(client, server, output);
        Assert.IsTrue(client.ClientCertificateSent);
        CollectionAssert.AreEqual(clientCredential.Certificate, server.ClientCertificates[0]);
        Assert.AreEqual(TlsSignatureScheme.Ed448, Tls12CertificateVerify.Decode(Body(output.MessagesToSend[2]), true).Value.SignatureAlgorithm);
    }

    // The key names SHA-512 as the one hash it signs with, so the request's SHA-256 scheme is passed over (measured with
    // curl 8.24.0 on OpenSSL, STD-597).
    [TestMethod]
    public void AnRsaPssClientCertificateRestrictedToAHashSignsWithTheRequestedSchemeOfThatHash()
    {
        TestServerCredential clientCredential = TestServerCredential.RsaPss(TlsSignatureScheme.RsaPssPssSha512, new RsaPssKeyRestriction(HashAlgorithmName.SHA512, HashAlgorithmName.SHA512, 64));
        Tls12TestServer server = new(TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256))
        {
            RequestClientCertificate = true,
            ClientCertificateSchemes = [TlsSignatureScheme.RsaPssPssSha256, TlsSignatureScheme.RsaPssPssSha512],
        };
        Tls12ClientHandshake client = Client(DefaultSettings with
        {
            SignatureAlgorithms = [TlsSignatureScheme.EcdsaSecp256r1Sha256, TlsSignatureScheme.RsaPssPssSha256, TlsSignatureScheme.RsaPssPssSha512],
            ClientCertificate = new TlsClientCertificate([clientCredential.Certificate], clientCredential.SigningKey),
        });

        Tls12HandshakeOutput output = Run(client, server);

        // The server has already checked the CertificateVerify against the certificate's RSA-PSS key.
        AssertCompletesWithServerKeys(client, server, output);
        Assert.AreEqual(TlsSignatureScheme.RsaPssPssSha512, Tls12CertificateVerify.Decode(Body(output.MessagesToSend[2]), true).Value.SignatureAlgorithm);
    }

    [TestMethod]
    public void AClientCertificateOnTlsOneOneSignsWithEcdsaOverSha1()
    {
        TestServerCredential clientCredential = Credential("ecdsa");
        Tls12TestServer server = new(TestServerCredential.Rsa(TlsSignatureScheme.RsaPkcs1Sha256)) { Version = TlsProtocolVersion.Tls11, CipherSuite = 0xc014, RequestClientCertificate = true };
        Tls12ClientHandshake client = Client(DefaultSettings with
        {
            MinimumVersion = TlsProtocolVersion.Tls11,
            ClientCertificate = new TlsClientCertificate([clientCredential.Certificate], clientCredential.SigningKey),
        });

        AssertCompletesWithServerKeys(client, server, Run(client, server));
        Assert.IsTrue(client.ClientCertificateSent);
    }

    [TestMethod]
    [DataRow(TlsProtocolVersion.Tls10)]
    [DataRow(TlsProtocolVersion.Tls11)]
    public void AnRsaClientCertificateBelowTlsOneTwoSignsTheMd5Sha1Block(TlsProtocolVersion version)
    {
        TestServerCredential clientCredential = Credential("rsa");
        Tls12TestServer server = new(TestServerCredential.Rsa(TlsSignatureScheme.RsaPkcs1Sha256)) { Version = version, CipherSuite = 0xc013, RequestClientCertificate = true };
        Tls12ClientHandshake client = Client(DefaultSettings with
        {
            MinimumVersion = TlsProtocolVersion.Tls10,
            ClientCertificate = new TlsClientCertificate([clientCredential.Certificate], clientCredential.SigningKey),
        });

        Tls12HandshakeOutput output = Run(client, server);

        // The server has already checked the CertificateVerify against the certificate's key by the MD5 + SHA-1 rule.
        AssertCompletesWithServerKeys(client, server, output);
        Assert.AreEqual(version, client.Version);
        Assert.IsTrue(client.ClientCertificateSent);
        CollectionAssert.AreEqual(clientCredential.Certificate, server.ClientCertificates[0]);
    }

    [TestMethod]
    [DataRow(TlsProtocolVersion.Tls12, "ed25519")]
    [DataRow(TlsProtocolVersion.Tls10, "rsa-pss")]
    [DataRow(TlsProtocolVersion.Tls12, "none")]
    public void WithoutAKeyThatCanSignTheClientSendsAnEmptyCertificate(TlsProtocolVersion version, string credential)
    {
        TestServerCredential? clientCredential = credential == "none" ? null : Credential(credential);
        TlsClientCertificate? certificate = clientCredential is null ? null : new TlsClientCertificate([clientCredential.Certificate], clientCredential.SigningKey);
        Tls12TestServer server = new(TestServerCredential.Rsa(TlsSignatureScheme.RsaPkcs1Sha256))
        {
            Version = version,
            CipherSuite = 0xc013,
            RequestClientCertificate = true,
            ClientCertificateSchemes = [TlsSignatureScheme.RsaPkcs1Sha256],
        };
        Tls12ClientHandshake client = Client(DefaultSettings with { MinimumVersion = TlsProtocolVersion.Tls10, ClientCertificate = certificate });

        AssertCompletesWithServerKeys(client, server, Run(client, server));
        Assert.IsTrue(client.ClientCertificateRequested);
        Assert.IsFalse(client.ClientCertificateSent);
        Assert.IsEmpty(server.ClientCertificates);
    }

    [TestMethod]
    public void AHelloRequestIsIgnoredDuringAndAfterTheHandshake()
    {
        byte[] helloRequest = new HandshakeMessage(HandshakeType.HelloRequest, []).Encode();
        Tls12TestServer server = new(TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256));
        Tls12ClientHandshake client = Client();

        Tls12HandshakeOutput output = Run(client, server, flight => [flight[0], new(TlsContentType.Handshake, helloRequest), .. flight[1..]]);
        Tls12HandshakeOutput after = client.ReceiveHandshake(helloRequest);
        Diagnostics.Act("HelloRequest after the handshake", Describe(client, after));

        Diagnostics.Assert("messages sent for the late HelloRequest", 0, after.MessagesToSend.Count);
        AssertCompletesWithServerKeys(client, server, output);
        Assert.IsNull(after.Failure);
        Assert.IsTrue(after.IsComplete);
        Assert.IsEmpty(after.MessagesToSend);
    }

    [TestMethod]
    public void MessagesSplitAcrossAndJoinedWithinRecordsAreReassembled()
    {
        Tls12TestServer server = new(TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256));
        Tls12ClientHandshake client = Client();
        byte[] flight = [.. server.Answer(client.Start().MessagesToSend[0].Bytes).SelectMany(message => message.Bytes)];
        List<Tls12OutgoingMessage> sent = [];
        Diagnostics.Arrange("server", Describe(server));
        Diagnostics.Arrange("server's first flight", $"{flight.Length} bytes in 7-byte chunks");

        using (Diagnostics.Phase("client takes the server's first flight in chunks"))
        {
            foreach (byte[] chunk in flight.Chunk(7))
            {
                sent.AddRange(client.ReceiveHandshake(chunk).MessagesToSend);
            }
        }

        Tls12HandshakeOutput output;
        using (Diagnostics.Phase("server's final flight"))
        {
            output = Deliver(client, server.ReceiveClientFlight(sent));
        }

        Diagnostics.Act("handshake", Describe(client, output));
        AssertCompletesWithServerKeys(client, server, output);
    }

    private static TestServerCredential Credential(string name) => name switch
    {
        "ecdsa" or "ecdsa256" => TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256),
        "ecdsa384" => TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP384, TlsSignatureScheme.EcdsaSecp384r1Sha384),
        "ed25519" => TestServerCredential.Ed25519(),
        "ed448" => TestServerCredential.Ed448(),
        "rsa" => TestServerCredential.Rsa(TlsSignatureScheme.RsaPkcs1Sha256),
        "rsa-pss" => TestServerCredential.RsaPss(TlsSignatureScheme.RsaPssPssSha256),
        "brainpoolP256r1" => TestServerCredential.Brainpool(BrainpoolCurve.BrainpoolP256r1, TlsSignatureScheme.BrainpoolP256r1Oid, TlsSignatureScheme.EcdsaSecp256r1Sha256),
        "brainpoolP384r1" => TestServerCredential.Brainpool(BrainpoolCurve.BrainpoolP384r1, TlsSignatureScheme.BrainpoolP384r1Oid, TlsSignatureScheme.EcdsaSecp384r1Sha384),
        "brainpoolP512r1" => TestServerCredential.Brainpool(BrainpoolCurve.BrainpoolP512r1, TlsSignatureScheme.BrainpoolP512r1Oid, TlsSignatureScheme.EcdsaSecp521r1Sha512),
        _ => null!,
    };

    private static string Hex(IEnumerable<ushort> values) => string.Join(", ", values.Select(value => $"0x{value:x4}"));

    private static string Extensions(ClientHello hello) => string.Join(", ", hello.Extensions.Select(extension => extension.Type));

    private static string Describe(Tls12ClientSettings settings) =>
        $"TLS {settings.MinimumVersion} to {settings.MaximumVersion}, "
        + (settings.CipherSuites.Count > 8 ? $"{settings.CipherSuites.Count} suites" : $"suites [{Hex(settings.CipherSuites)}]")
        + $", groups [{Hex(settings.SupportedGroups)}], {settings.SignatureAlgorithms.Count} signature schemes"
        + $", ALPN [{string.Join(", ", settings.ApplicationProtocols)}], ticket {settings.OfferSessionTicket}, extended master secret {settings.OfferExtendedMasterSecret}"
        + $", encrypt-then-MAC {settings.OfferEncryptThenMac}, OCSP {settings.RequestOcspStatus}, pad {settings.PadHello}, server name length {settings.ServerName?.Length ?? 0}"
        + $", resuming {settings.SessionToResume is not null}, client certificate {settings.ClientCertificate is not null}";

    private static string Describe(Tls12TestServer server) =>
        $"{server.Version}, suite 0x{server.CipherSuite:x4}, ECDHE group 0x{server.EcdheGroup:x4}, DHE group {server.DheGroup.PrimeLength} bytes"
        + $", signature scheme {(server.SignatureScheme is { } scheme ? $"0x{scheme:x4}" : "default")}, ALPN {server.ApplicationProtocol ?? "none"}"
        + $", ticket {server.IssueTicket}, client certificate requested {server.RequestClientCertificate}";

    private static string Describe(Tls12ClientHandshake client, Tls12HandshakeOutput output) =>
        $"complete {output.IsComplete}, failure {output.Failure?.Alert.ToString() ?? "none"}, {client.Version?.ToString() ?? "no version"}"
        + $", suite {(client.CipherSuite is { } suite ? $"0x{suite.Code:x4}" : "none")}, group {(client.NegotiatedGroup is { } group ? $"0x{group:x4}" : "none")}"
        + $", resumed {client.IsResumed}, {output.MessagesToSend.Count} messages sent";

    /// <summary>Builds the client, writing its settings as an ARRANGE line.</summary>
    private Tls12ClientHandshake Client(Tls12ClientSettings? settings = null, IServerCertificateVerifier? verifier = null)
    {
        Diagnostics.Arrange("client settings", Describe(settings ?? DefaultSettings));
        return Tls12HandshakeDriver.Client(settings, verifier);
    }

    /// <summary>
    /// Runs the handshake through <see cref="Tls12HandshakeDriver.Run" /> with a PHASE line for
    /// each flight, writing the server as an ARRANGE line and how the handshake ended as an ACT line.
    /// </summary>
    private Tls12HandshakeOutput Run(Tls12ClientHandshake client, Tls12TestServer server, Func<List<Tls12OutgoingMessage>, List<Tls12OutgoingMessage>>? replaceFlight = null)
    {
        Diagnostics.Arrange("server", Describe(server));
        Tls12HandshakeOutput output = Tls12HandshakeDriver.Run(client, server, replaceFlight, diagnostics: Diagnostics);
        Diagnostics.Act("handshake", Describe(client, output));
        return output;
    }

    /// <summary>Protects <paramref name="content" /> under one side's write keys and checks the other side's read state recovers it.</summary>
    private void AssertProtects(Tls12RecordProtectionParameters protection, Tls12WriteKeys writeKeys, Tls12WriteKeys peerReadKeys, ReadOnlySpan<byte> content)
    {
        using Tls12RecordWriteState write = Tls12RecordWriteState.Create(protection, writeKeys, SystemTlsRandomSource.Instance);
        using Tls12RecordReadState read = Tls12RecordReadState.Create(protection, peerReadKeys);
        byte[] record = write.Protect(TlsContentType.ApplicationData, content);
        byte[] recovered = read.Unprotect(TlsContentType.ApplicationData, record.AsSpan(5)).Value!;
        Diagnostics.Diff("application data round trip", content, recovered);
        CollectionAssert.AreEqual(content.ToArray(), recovered);
    }

    /// <summary>Writes the failure, completion, key block and master secret against the server's, then asserts them.</summary>
    private void AssertCompletesWithServerKeys(Tls12ClientHandshake client, Tls12TestServer server, Tls12HandshakeOutput output)
    {
        Diagnostics.Assert("failure", "none", output.Failure?.Alert.ToString() ?? "none");
        Diagnostics.Assert("handshake complete", true, output.IsComplete);
        Diagnostics.Diff("key block", KeyBlockComparer.Flatten(server.KeyBlock), KeyBlockComparer.Flatten(client.KeyBlock));
        Diagnostics.Diff("master secret", server.MasterSecret, client.Session?.MasterSecret ?? []);
        Assert.IsNull(output.Failure);
        Assert.IsTrue(output.IsComplete);
        Assert.IsTrue(client.IsComplete);
        Assert.AreEqual(server.KeyBlock, client.KeyBlock, KeyBlockComparer.Instance);
        CollectionAssert.AreEqual(server.MasterSecret, client.Session!.MasterSecret);
    }

    private sealed class KeyBlockComparer : IEqualityComparer<Tls12KeyBlock?>
    {
        public static readonly KeyBlockComparer Instance = new();

        public bool Equals(Tls12KeyBlock? x, Tls12KeyBlock? y) => Flatten(x).SequenceEqual(Flatten(y));

        public int GetHashCode(Tls12KeyBlock? obj) => 0;

        public static byte[] Flatten(Tls12KeyBlock? block) => block is null
            ? []
            : [.. block.ClientWrite.MacKey, .. block.ClientWrite.Key, .. block.ClientWrite.Iv, .. block.ServerWrite.MacKey, .. block.ServerWrite.Key, .. block.ServerWrite.Iv];
    }
}
