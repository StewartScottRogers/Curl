using System.Security.Cryptography;
using Curl.Tls;
using X509CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Quic;

/// <summary>
/// The TLS 1.3 server half of <see cref="QuicTestServer" />, built from <c>Curl.Tls</c>'s own
/// codecs, key schedule and signing key with a generated ECDSA P-256 certificate. It
/// answers a ClientHello with the ServerHello and the encrypted flight (EncryptedExtensions
/// with ALPN and <c>quic_transport_parameters</c>, Certificate, CertificateVerify, Finished)
/// and checks the client's Finished, and its CertificateVerify when <see cref="ClientSignatureSchemes" /> asks for a certificate, against its own transcript.
/// </summary>
internal sealed class QuicTestTlsServer : IDisposable
{
    private static readonly Lazy<(byte[] Certificate, ECDsa Key)> Credential = new(CreateCredential);

    private readonly List<byte[]> transcript = [];

    private readonly Tls13CipherSuite suite;

    private readonly X25519KeyShare share = new(RandomNumberGenerator.GetBytes(32));

    private readonly List<byte> clientFlight = [];

    public QuicTestTlsServer(ushort cipherSuite) => suite = Tls13CipherSuite.Find(cipherSuite)!;

    public Tls13CipherSuite Suite => suite;

    /// <summary>Gets the signature schemes a CertificateRequest in the flight lists; empty to ask for no client certificate.</summary>
    public IReadOnlyList<ushort> ClientSignatureSchemes { get; init; } = [];

    /// <summary>Gets the OCSP response stapled to the certificate, or <see langword="null" /> for none.</summary>
    public byte[]? StapledOcspResponse { get; init; }

    /// <summary>Gets the DER certificates the client answered a CertificateRequest with, none for an empty Certificate, or <see langword="null" /> before it did.</summary>
    public IReadOnlyList<byte[]>? ClientCertificates { get; private set; }

    public byte[] ClientHandshakeSecret { get; private set; } = [];

    public byte[] ServerHandshakeSecret { get; private set; } = [];

    public byte[] ClientApplicationSecret { get; private set; } = [];

    public byte[] ServerApplicationSecret { get; private set; } = [];

    /// <summary>Gets the ClientHello the client sent, decoded.</summary>
    public ClientHello? ClientHello { get; private set; }

    /// <summary>Answers a whole ClientHello message with the ServerHello and the encrypted flight.</summary>
    public (byte[] ServerHello, byte[] Flight) Answer(byte[] clientHelloMessage, string? applicationProtocol, byte[]? transportParameters)
    {
        ClientHello = Tls.ClientHello.Decode(HandshakeMessageReader.Read(clientHelloMessage).Message!.Body).Value;
        transcript.Add(clientHelloMessage);
        IReadOnlyList<KeyShareEntry> offered = KeyShareExtension.DecodeClientShares(Find(TlsExtensionType.KeyShare)!).Value;
        KeyShareEntry clientShare = offered.Single(entry => entry.Group == TlsNamedGroup.X25519);
        byte[] serverHello = new ServerHello(
            0x0303,
            RandomNumberGenerator.GetBytes(32),
            ClientHello.LegacySessionId,
            suite.Code,
            0,
            [KeyShareExtension.EncodeServerShare(share.Entry), SupportedVersionsExtension.EncodeSelected(0x0304)]).Encode();
        transcript.Add(serverHello);
        return (serverHello, EncryptedFlight(share.ComputeSharedSecret(clientShare.KeyExchange)!, applicationProtocol, transportParameters));
    }

    /// <summary>
    /// Takes the client's Handshake-level bytes, which may arrive in pieces: keeps its certificates, checks an ECDSA P-256
    /// CertificateVerify against them, and checks its Finished.
    /// </summary>
    /// <returns><see langword="true" /> once the client's Finished has arrived and checked out.</returns>
    public bool ReceiveClientFlight(byte[] bytes)
    {
        clientFlight.AddRange(bytes);
        while (HandshakeMessageReader.Read(clientFlight.ToArray()) is { Message: { } message, BytesConsumed: var consumed })
        {
            clientFlight.RemoveRange(0, consumed);
            if (message.Type == HandshakeType.Finished)
            {
                CollectionAssert.AreEqual(suite.KeySchedule.ComputeFinishedVerifyData(ClientHandshakeSecret, TranscriptHash()), message.Body);
                return true;
            }

            if (message.Type == HandshakeType.Certificate)
            {
                ClientCertificates = [.. CertificateMessage.Decode(message.Body).Value!.CertificateList.Select(entry => entry.CertificateData)];
            }
            else
            {
                Assert.AreEqual(HandshakeType.CertificateVerify, message.Type);
                CheckClientSignature(CertificateVerify.Decode(message.Body).Value!);
            }

            transcript.Add(message.Encode());
        }

        return false;
    }

    public void Dispose() => share.Dispose();

    private static (byte[] Certificate, ECDsa Key) CreateCredential()
    {
        ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var certificate = new X509CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        return (certificate.RawData, key);
    }

    private byte[]? Find(TlsExtensionType type) => ClientHello!.Extensions.FirstOrDefault(extension => extension.Type == type)?.Data;

    private byte[] EncryptedFlight(byte[] sharedSecret, string? applicationProtocol, byte[]? transportParameters)
    {
        Tls13KeySchedule schedule = suite.KeySchedule;
        byte[] handshakeSecret = schedule.ComputeHandshakeSecret(schedule.ComputeEarlySecret(null), sharedSecret);
        byte[] serverHelloHash = TranscriptHash();
        ClientHandshakeSecret = schedule.DeriveClientHandshakeTrafficSecret(handshakeSecret, serverHelloHash);
        ServerHandshakeSecret = schedule.DeriveServerHandshakeTrafficSecret(handshakeSecret, serverHelloHash);
        byte[] masterSecret = schedule.ComputeMasterSecret(handshakeSecret);

        List<TlsExtension> extensions = [];
        if (applicationProtocol is not null)
        {
            extensions.Add(ApplicationLayerProtocolNegotiationExtension.Encode([applicationProtocol]));
        }

        if (transportParameters is not null)
        {
            extensions.Add(QuicTransportParametersExtension.Encode(transportParameters));
        }

        List<byte[]> flight = [];
        Add(flight, new EncryptedExtensions(extensions).Encode());
        if (ClientSignatureSchemes.Count > 0)
        {
            Add(flight, new CertificateRequest([], [SignatureAlgorithmsExtension.Encode(ClientSignatureSchemes)]).Encode());
        }

        TlsExtension[] stapled = StapledOcspResponse is { } response ? [StatusRequestExtension.EncodeOcspResponse(response)] : [];
        Add(flight, new CertificateMessage([], [new CertificateEntry(Credential.Value.Certificate, stapled)]).Encode());
        byte[] content = TlsSignatureScheme.BuildCertificateVerifyContent(true, TranscriptHash());
        Add(flight, new CertificateVerify(TlsSignatureScheme.EcdsaSecp256r1Sha256, new EcdsaTlsSigningKey(Credential.Value.Key).Sign(TlsSignatureScheme.EcdsaSecp256r1Sha256, content)).Encode());
        Add(flight, new Finished(schedule.ComputeFinishedVerifyData(ServerHandshakeSecret, TranscriptHash())).Encode());
        byte[] serverFinishedHash = TranscriptHash();
        ClientApplicationSecret = schedule.DeriveClientApplicationTrafficSecret(masterSecret, serverFinishedHash);
        ServerApplicationSecret = schedule.DeriveServerApplicationTrafficSecret(masterSecret, serverFinishedHash);
        return [.. flight.SelectMany(message => message)];
    }

    private void CheckClientSignature(CertificateVerify verify)
    {
        using var certificate = System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadCertificate(ClientCertificates![0]);
        using ECDsa key = System.Security.Cryptography.X509Certificates.ECDsaCertificateExtensions.GetECDsaPublicKey(certificate)!;
        byte[] content = TlsSignatureScheme.BuildCertificateVerifyContent(false, TranscriptHash());
        Assert.IsTrue(key.VerifyData(content, verify.Signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence), "the client's CertificateVerify");
    }

    private void Add(List<byte[]> flight, byte[] message)
    {
        flight.Add(message);
        transcript.Add(message);
    }

    private byte[] TranscriptHash()
    {
        using IncrementalHash hash = IncrementalHash.CreateHash(suite.KeySchedule.HashAlgorithm);
        foreach (byte[] message in transcript)
        {
            hash.AppendData(message);
        }

        return hash.GetHashAndReset();
    }
}
