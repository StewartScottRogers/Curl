using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Curl.Cryptography;
using State = Curl.Tls.Tls12ClientHandshakeState;
using Step = Curl.Tls.Tls12ServerFlightStep;

namespace Curl.Tls;

/// <summary>
/// The TLS 1.2, 1.1 and 1.0 client handshake (RFC 5246 section 7, RFC 4346, RFC 2246) as a
/// message-level state machine with no I/O (ADR-0140): the caller passes in the server's
/// handshake bytes and ChangeCipherSpec records, and sends the messages each step returns,
/// switching its record write state to <see cref="KeyBlock" />'s client keys after the
/// ChangeCipherSpec it sends, and its read state to the server keys after
/// <see cref="ReceiveChangeCipherSpec" /> accepts the server's. Covers ECDHE (X25519, x448,
/// the NIST curves and the brainpool curves), DHE with server-chosen parameters, RSA and anonymous key exchange
/// over every <see cref="Tls12CipherSuite" />, the ServerKeyExchange signature, secure
/// renegotiation's <c>renegotiation_info</c> (RFC 5746), the extended master secret
/// (RFC 7627), encrypt-then-MAC (RFC 7366), ALPN, SNI, <c>status_request</c> with the
/// CertificateStatus handed to the verifier, resumption by session ID and by ticket (RFC
/// 5077), and an optional client certificate; the server's chain goes to
/// <see cref="IServerCertificateVerifier" />.
/// </summary>
public sealed class Tls12ClientHandshake
{
    private const int PreMasterSecretLength = 48;

    // RFC 7627, RFC 7366, RFC 5077 and RFC 6066: the ServerHello echoes these with empty data.
    private static readonly TlsExtensionType[] EmptyEchoes =
    [
        TlsExtensionType.ExtendedMasterSecret,
        TlsExtensionType.EncryptThenMac,
        TlsExtensionType.SessionTicket,
        TlsExtensionType.StatusRequest,
    ];

    // ECDHE_RSA and DHE_RSA suites also authenticate with an id-RSASSA-PSS certificate, which signs only rsa_pss_pss_*
    // (RFC 8446 section 4.2.3) and cannot decrypt an RSA key exchange (measured with curl 8.24.0 on OpenSSL, STD-597).
    private static readonly string[] RsaKeyOids = [TlsSignatureScheme.RsaEncryptionOid, TlsSignatureScheme.RsaSsaPssOid];

    // ECDHE_ECDSA suites authenticate with an ECDSA or an EdDSA certificate (RFC 8422 section 5.3).
    private static readonly string[] EcdsaKeyOids = [TlsSignatureScheme.EcPublicKeyOid, TlsSignatureScheme.Ed25519Oid, TlsSignatureScheme.Ed448Oid];

    private static readonly string[] DsaKeyOids = [TlsSignatureScheme.DsaOid];

    private readonly Tls12ClientSettings settings;
    private readonly ITlsRandomSource random;
    private readonly IServerCertificateVerifier verifier;
    private readonly List<byte> received = [];
    private readonly List<byte> transcript = [];
    private ClientHello? clientHello;
    private byte[] serverRandom = [];
    private bool serverChoseVersionBelowMinimum;
    private byte[] serverSessionId = [];
    private State state = State.Start;
    private Step lastStep;
    private bool certificateAwaitsVerification;
    private bool ticketExpected;
    private bool statusExpected;
    private bool encryptThenMac;
    private TlsCertificatePublicKey? serverKey;
    private Tls12CertificateRequest? certificateRequest;
    private TlsClientCertificate? presentedCertificate;
    private byte[] preMasterSecret = [];
    private byte[] clientExchangeKeys = [];
    private byte[] masterSecret = [];
    private Tls12NewSessionTicket? newTicket;
    private object? certificateRejection;
    private OcspStapleOutcome? certificateStatusRejection;
    private bool clientCertificateChainRefused;
    private bool clientKeyRequiresLongerSalt;
    private bool dhePrimeTooSmall;
    private bool messageRefusedByHeader;
    private bool certificateLengthMismatched;
    private TlsReadFault? readFault;
    private TlsRefusedSignature? refusedSignature;
    private bool tls13Offered;

    /// <summary>Creates a handshake that has not started.</summary>
    /// <param name="settings">What to offer and present.</param>
    /// <param name="random">Where the hello random, session ID, key shares and pre-master secret come from.</param>
    /// <param name="verifier">Verifies the server's certificate chain.</param>
    /// <exception cref="ArgumentException">The settings cannot drive a handshake.</exception>
    public Tls12ClientHandshake(Tls12ClientSettings settings, ITlsRandomSource random, IServerCertificateVerifier verifier)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(verifier);
        settings.Validate();
        this.settings = settings;
        this.random = random;
        this.verifier = verifier;
    }

    /// <summary>Gets a value indicating whether the handshake has completed.</summary>
    public bool IsComplete => state == State.Connected;

    /// <summary>Gets a value indicating whether the server has sent part of a handshake message whose rest has not arrived.</summary>
    public bool HoldsPartialMessage => received.Count > 0;

    /// <summary>Gets why the handshake failed, or <see langword="null" /> while it has not.</summary>
    public TlsHandshakeFailure? Failure { get; private set; }

    /// <summary>
    /// Gets or sets what is handed each whole handshake message received, header included,
    /// before the handshake acts on it; a connection sets it to tell its <see cref="TlsHandshakeMessageObserver" />.
    /// </summary>
    internal Action<byte[]>? MessageReceived { get; set; }

    /// <summary>Gets the version the server chose, once its ServerHello has arrived.</summary>
    public TlsProtocolVersion? Version { get; private set; }

    /// <summary>Gets the cipher suite the server chose, once its ServerHello has arrived.</summary>
    public Tls12CipherSuite? CipherSuite { get; private set; }

    /// <summary>Gets a value indicating whether the server resumed the offered session (an abbreviated handshake).</summary>
    public bool IsResumed { get; private set; }

    /// <summary>Gets a value indicating whether the master secret is the extended master secret (RFC 7627).</summary>
    public bool ExtendedMasterSecret { get; private set; }

    /// <summary>Gets the ECDHE group of the key exchange, or <see langword="null" /> for any other key exchange.</summary>
    public ushort? NegotiatedGroup { get; private set; }

    /// <summary>Gets the signature scheme the server signed its ServerKeyExchange with, once that signature has verified; <see langword="null" /> for RSA and anonymous key exchange, a resumed handshake, and TLS 1.0 and 1.1, whose signatures name no scheme.</summary>
    public ushort? PeerSignatureScheme { get; private set; }

    /// <summary>Gets the algorithm OID of the server certificates public key that signed the ServerKeyExchange, once that signature has verified; <see langword="null" /> when no signed ServerKeyExchange was verified.</summary>
    public string? PeerSignatureKeyAlgorithmOid { get; private set; }

    /// <summary>Gets the ALPN protocol the server chose, or <see langword="null" /> when it chose none.</summary>
    public string? ApplicationProtocol { get; private set; }

    /// <summary>Gets the server's DER certificates, leaf first, once its Certificate has arrived.</summary>
    public IReadOnlyList<byte[]> ServerCertificates { get; private set; } = [];

    /// <summary>Gets the DER OCSP response the server stapled in its CertificateStatus, or <see langword="null" />.</summary>
    public byte[]? OcspResponse { get; private set; }

    /// <summary>
    /// Gets the outcome of the stapled OCSP response check, once the verifier has accepted
    /// the server's chain in a full handshake, when <see cref="Tls12ClientSettings.RequestOcspStatus" />
    /// asks for one; otherwise <see langword="null" />. A resumed session presents no
    /// certificate, so it is not checked.
    /// </summary>
    public OcspStapleOutcome? CertificateStatus { get; private set; }

    /// <summary>Gets a value indicating whether the server sent a CertificateRequest.</summary>
    public bool ClientCertificateRequested => certificateRequest is not null;

    /// <summary>Gets a value indicating whether the client answered a CertificateRequest with a certificate and CertificateVerify.</summary>
    public bool ClientCertificateSent { get; private set; }

    /// <summary>Gets the record protection the suite gives, once the keys are known.</summary>
    public Tls12RecordProtectionParameters? RecordProtection { get; private set; }

    /// <summary>
    /// Gets both sides' write keys, once known: before the client's ChangeCipherSpec is
    /// returned in a full handshake, and from the ServerHello in a resumed one.
    /// </summary>
    public Tls12KeyBlock? KeyBlock { get; private set; }

    /// <summary>Gets the session to resume later, once the handshake has completed.</summary>
    public Tls12Session? Session { get; private set; }

    /// <summary>Gets the verify data of the client's Finished, once it is sent.</summary>
    internal byte[] ClientVerifyData { get; private set; } = [];

    /// <summary>Gets the verify data of the server's Finished, once it has been checked.</summary>
    internal byte[] ServerVerifyData { get; private set; } = [];

    private TlsPrf Prf => CipherSuite!.PrfFor(Version!.Value);

    /// <summary>Creates the handshake that renegotiates this completed one on the same connection.</summary>
    /// <returns>A handshake that has not started.</returns>
    internal Tls12ClientHandshake CreateRenegotiation() => new(settings.ForRenegotiationOf(this), random, verifier);

    /// <summary>Starts the handshake: builds the ClientHello.</summary>
    /// <returns>The ClientHello to send.</returns>
    /// <exception cref="InvalidOperationException">The handshake has already started.</exception>
    public Tls12HandshakeOutput Start()
    {
        if (state != State.Start)
        {
            throw new InvalidOperationException("The handshake has already started.");
        }

        byte[] clientRandom = new byte[ClientHello.RandomLength];
        random.Fill(clientRandom);
        clientHello = Tls12ClientHelloBuilder.Build(settings, clientRandom, SessionIdToOffer());
        List<Tls12OutgoingMessage> output = [];
        Send(clientHello.Encode(), output);
        state = State.WaitServerHello;
        return Build(output);
    }

    /// <summary>
    /// Starts the handshake from a ClientHello another handshake already sent: the TLS 1.3
    /// hello <see cref="TlsClientConnection" /> sends offering this handshake's versions and
    /// suites too, answered by a TLS 1.2-or-below ServerHello. The hello enters the
    /// transcript as sent, and since it offered TLS 1.3 either RFC 8446 section 4.1.3
    /// downgrade sentinel in the ServerHello is <c>illegal_parameter</c>.
    /// </summary>
    /// <param name="sent">The ClientHello the server answered.</param>
    /// <exception cref="InvalidOperationException">The handshake has already started.</exception>
    internal void StartFrom(ClientHello sent)
    {
        if (state != State.Start)
        {
            throw new InvalidOperationException("The handshake has already started.");
        }

        clientHello = sent;
        transcript.AddRange(sent.Encode());
        tls13Offered = true;
        state = State.WaitServerHello;
    }

    /// <summary>
    /// Takes the content of handshake records from the server: any number of whole or
    /// partial messages. A message split across calls is held until it is whole. After a
    /// failure every call returns the same failure and nothing else.
    /// </summary>
    /// <param name="bytes">The handshake bytes.</param>
    /// <returns>What to send, and whether the handshake completed or failed.</returns>
    /// <exception cref="InvalidOperationException"><see cref="Start" /> has not been called.</exception>
    public Tls12HandshakeOutput ReceiveHandshake(ReadOnlySpan<byte> bytes)
    {
        RequireStarted();
        List<Tls12OutgoingMessage> output = [];
        if (state != State.Failed)
        {
            received.AddRange(bytes);
            while (state != State.Failed && TryReadMessage(out HandshakeMessage? message, out byte[] encoded))
            {
                VerifyServerCertificatesBefore(message!.Type);
                if (state != State.Failed)
                {
                    MessageReceived?.Invoke(encoded);
                    ReceiveMessage(message, encoded, output);
                }
            }
        }

        return Build(output);
    }

    /// <summary>
    /// Takes the content of the server's ChangeCipherSpec record. It is accepted only where
    /// the server's Finished is due next and no handshake message is partly received; then
    /// the caller switches its read state to <see cref="KeyBlock" />'s server keys.
    /// </summary>
    /// <param name="content">The record content, the single byte 1.</param>
    /// <returns>Nothing to send, or the failure: <c>unexpected_message</c> out of place, <c>decode_error</c> for other content.</returns>
    /// <exception cref="InvalidOperationException"><see cref="Start" /> has not been called.</exception>
    public Tls12HandshakeOutput ReceiveChangeCipherSpec(ReadOnlySpan<byte> content)
    {
        RequireStarted();
        if (state == State.Failed)
        {
            return Build([]);
        }

        if (state != State.WaitChangeCipherSpec || received.Count > 0)
        {
            Fail(TlsAlertDescription.UnexpectedMessage);
        }
        else if (!content.SequenceEqual(Tls12OutgoingMessage.ChangeCipherSpec.Bytes))
        {
            Fail(TlsAlertDescription.DecodeError);
        }
        else
        {
            state = State.WaitFinished;
        }

        return Build([]);
    }

    private static byte[]? FindExtension(IReadOnlyList<TlsExtension> extensions, TlsExtensionType type) =>
        extensions.FirstOrDefault(extension => extension.Type == type)?.Data;

    private TlsAlertDescription? CheckRenegotiationInfo(byte[]? data)
    {
        if (data is null)
        {
            return CheckServerWithoutRenegotiationInfo();
        }

        TlsDecodeResult<byte[]> decoded = RenegotiationInfoExtension.Decode(data);
        if (!decoded.Succeeded)
        {
            return decoded.Alert;
        }

        byte[] expected = settings.Renegotiated is { } renegotiated ? [.. renegotiated.ClientVerifyData, .. renegotiated.ServerVerifyData] : [];
        return CryptographicOperations.FixedTimeEquals(decoded.Value, expected) ? null : TlsAlertDescription.HandshakeFailure;
    }

    // RFC 5746 section 3.4: without the extension the server may be open to renegotiation
    // attacks, and OpenSSL, like this client, refuses it unless told SSL_OP_LEGACY_SERVER_CONNECT.
    private TlsAlertDescription? CheckServerWithoutRenegotiationInfo()
    {
        if (settings is { AcceptsServerWithoutRenegotiationInfo: true, Renegotiated: null })
        {
            return null;
        }

        readFault = TlsReadFault.UnsafeLegacyRenegotiation;
        return TlsAlertDescription.HandshakeFailure;
    }

    /// <summary>OpenSSL refuses a renegotiation that drops the extended master secret ("inconsistent extms").</summary>
    private TlsAlertDescription? CheckExtendedMasterSecretKept() =>
        settings.Renegotiated is { ExtendedMasterSecret: true } && !ExtendedMasterSecret ? TlsAlertDescription.HandshakeFailure : null;

    private void RequireStarted()
    {
        if (state == State.Start)
        {
            throw new InvalidOperationException("Start the handshake before passing it the server's records.");
        }
    }

    private byte[] SessionIdToOffer()
    {
        Tls12Session? session = settings.SessionToResume;
        if (session?.Ticket is null)
        {
            return session?.SessionId ?? [];
        }

        // RFC 5077 section 3.4: a random session ID tells the client whether the ticket was accepted.
        byte[] sessionId = new byte[32];
        random.Fill(sessionId);
        return sessionId;
    }

    private bool TryReadMessage(out HandshakeMessage? message, out byte[] encoded)
    {
        HandshakeMessageReadResult read = HandshakeMessageReader.Read(CollectionsMarshal.AsSpan(received), RefusalOf);
        message = read.Message;
        encoded = [.. received.Take(read.BytesConsumed)];
        received.RemoveRange(0, read.BytesConsumed);
        if (read.Alert is { } alert)
        {
            messageRefusedByHeader = true;
            Fail(alert);
        }

        return message is not null;
    }

    /// <summary>Judges a message by its header, as OpenSSL does before it reads the body: whether its type may come now, then its length.</summary>
    private TlsAlertDescription? RefusalOf(HandshakeType type, int length)
    {
        // RFC 5246 section 7.4.1.1: a HelloRequest is ignored while a handshake runs. OpenSSL takes one that has a body for a message out of place.
        if (type == HandshakeType.HelloRequest)
        {
            return length == 0 ? null : TlsAlertDescription.UnexpectedMessage;
        }

        bool expected = state == State.WaitServerFlight ? CanFollow(StepOf(type)) : type == ExpectedType();
        return expected ? HandshakeMessageLimits.RefusalInTls12Of(type, length) : TlsAlertDescription.UnexpectedMessage;
    }

    private void ReceiveMessage(HandshakeMessage message, byte[] encoded, List<Tls12OutgoingMessage> output)
    {
        // RFC 5246 section 7.4.1.1: a HelloRequest stays out of the transcript, and is ignored
        // while a handshake runs.
        if (message.Type == HandshakeType.HelloRequest)
        {
            return;
        }

        // The Finished is checked against the transcript before it and appends itself.
        if (message.Type != HandshakeType.Finished)
        {
            transcript.AddRange(encoded);
        }

        if (Dispatch(message.Type, message.Body, encoded, output) is { } alert)
        {
            Fail(alert);
        }
    }

    private TlsAlertDescription? Dispatch(HandshakeType type, byte[] body, byte[] encoded, List<Tls12OutgoingMessage> output)
    {
        if (state == State.WaitServerFlight)
        {
            return ReceiveServerFlightMessage(type, body, output);
        }

        return type switch
        {
            HandshakeType.ServerHello => ReceiveServerHello(body),
            HandshakeType.NewSessionTicket => ReceiveNewSessionTicket(body),
            _ => ReceiveFinished(body, encoded, output),
        };
    }

    /// <summary>The one message the state takes outside the server's flight, or none while a ChangeCipherSpec is due or after completion.</summary>
    private HandshakeType? ExpectedType() => state switch
    {
        State.WaitServerHello => HandshakeType.ServerHello,
        State.WaitNewSessionTicket => HandshakeType.NewSessionTicket,
        State.WaitFinished => HandshakeType.Finished,
        _ => null,
    };

    private TlsAlertDescription? ReceiveServerHello(byte[] body)
    {
        TlsDecodeResult<ServerHello> decoded = ServerHello.Decode(body);
        if (!decoded.Succeeded)
        {
            return Refuse(decoded);
        }

        ServerHello hello = decoded.Value;
        TlsAlertDescription? alert = CheckServerVersion(hello) ?? CheckServerChoices(hello) ?? ReadServerHelloExtensions(hello.Extensions);
        if (alert is not null)
        {
            return alert;
        }

        Version = (TlsProtocolVersion)hello.LegacyVersion;
        CipherSuite = Tls12CipherSuite.Find(hello.CipherSuite);
        serverRandom = hello.Random;
        serverSessionId = hello.LegacySessionIdEcho;
        IsResumed = ResumesOfferedSession();
        return IsResumed ? Resume(settings.SessionToResume!) : StartFullHandshake();
    }

    private bool ResumesOfferedSession() =>
        settings.SessionToResume is not null
        && clientHello!.LegacySessionId.Length > 0
        && serverSessionId.AsSpan().SequenceEqual(clientHello.LegacySessionId);

    private TlsAlertDescription? CheckServerVersion(ServerHello hello)
    {
        TlsProtocolVersion version = (TlsProtocolVersion)hello.LegacyVersion;
        if (version < settings.MinimumVersion || version > settings.HighestAcceptedVersion)
        {
            serverChoseVersionBelowMinimum = version < settings.MinimumVersion;
            return TlsAlertDescription.ProtocolVersion;
        }

        return IsDowngrade(hello.Random, version) ? TlsAlertDescription.IllegalParameter : null;
    }

    // RFC 8446 section 4.1.3: a client that offered TLS 1.3 refuses either downgrade
    // sentinel, and a TLS 1.2 client a TLS 1.1 or 1.0 ServerHello that carries the second.
    private bool IsDowngrade(byte[] serverRandom, TlsProtocolVersion version) =>
        tls13Offered
            ? HasDowngradeSentinel(serverRandom)
            : settings.MaximumVersion == TlsProtocolVersion.Tls12
                && version != TlsProtocolVersion.Tls12
                && serverRandom.AsSpan(24).SequenceEqual("DOWNGRD\0"u8);

    private static bool HasDowngradeSentinel(byte[] serverRandom) =>
        serverRandom.AsSpan(24, 7).SequenceEqual("DOWNGRD"u8) && serverRandom[31] <= 1;

    private TlsAlertDescription? CheckServerChoices(ServerHello hello)
    {
        Tls12CipherSuite? suite = Tls12CipherSuite.Find(hello.CipherSuite);
        bool valid = suite is not null
            && clientHello!.CipherSuites.Contains(suite.Code)
            && (!suite.RequiresTls12 || hello.LegacyVersion == (ushort)TlsProtocolVersion.Tls12)
            && hello.LegacyCompressionMethod == 0;
        return valid ? null : TlsAlertDescription.IllegalParameter;
    }

    private TlsAlertDescription? ReadServerHelloExtensions(IReadOnlyList<TlsExtension> extensions)
    {
        if (!extensions.All(extension => clientHello!.Extensions.Any(offered => offered.Type == extension.Type)))
        {
            return TlsAlertDescription.UnsupportedExtension;
        }

        if (extensions.Any(extension => EmptyEchoes.Contains(extension.Type) && extension.Data.Length != 0))
        {
            return TlsAlertDescription.DecodeError;
        }

        ExtendedMasterSecret = FindExtension(extensions, TlsExtensionType.ExtendedMasterSecret) is not null;
        TlsAlertDescription? alert = CheckRenegotiationInfo(FindExtension(extensions, TlsExtensionType.RenegotiationInfo))
            ?? CheckExtendedMasterSecretKept()
            ?? ReadApplicationProtocol(FindExtension(extensions, TlsExtensionType.ApplicationLayerProtocolNegotiation));
        encryptThenMac = FindExtension(extensions, TlsExtensionType.EncryptThenMac) is not null;
        ticketExpected = FindExtension(extensions, TlsExtensionType.SessionTicket) is not null;
        statusExpected = FindExtension(extensions, TlsExtensionType.StatusRequest) is not null;
        return alert;
    }

    private TlsAlertDescription? ReadApplicationProtocol(byte[]? data)
    {
        if (data is null)
        {
            return null;
        }

        TlsDecodeResult<IReadOnlyList<string>> decoded = ApplicationLayerProtocolNegotiationExtension.Decode(data);
        if (!decoded.Succeeded)
        {
            return decoded.Alert;
        }

        if (decoded.Value.Count != 1 || !settings.ApplicationProtocols.Contains(decoded.Value[0]))
        {
            return TlsAlertDescription.IllegalParameter;
        }

        ApplicationProtocol = decoded.Value[0];
        return null;
    }

    private TlsAlertDescription? Resume(Tls12Session session)
    {
        if (Version != session.Version || CipherSuite!.Code != session.CipherSuite)
        {
            return TlsAlertDescription.IllegalParameter;
        }

        // RFC 7627 section 5.3: the resumption must agree with the session on the extended master secret.
        if (ExtendedMasterSecret != session.ExtendedMasterSecret)
        {
            return TlsAlertDescription.HandshakeFailure;
        }

        masterSecret = session.MasterSecret;
        InstallKeys();
        AwaitServerFinish();
        return null;
    }

    private TlsAlertDescription? StartFullHandshake()
    {
        lastStep = Step.ServerHello;
        state = State.WaitServerFlight;
        return null;
    }

    private TlsAlertDescription? ReceiveServerFlightMessage(HandshakeType type, byte[] body, List<Tls12OutgoingMessage> output)
    {
        Step step = StepOf(type);
        lastStep = step;
        return step switch
        {
            Step.Certificate => ReceiveCertificate(body),
            Step.CertificateStatus => ReceiveCertificateStatus(body),
            Step.ServerKeyExchange => ReceiveServerKeyExchange(body),
            Step.CertificateRequest => ReceiveCertificateRequest(body),
            _ => ReceiveServerHelloDone(output),
        };
    }

    // The chain goes to the verifier once any CertificateStatus has had its chance to arrive, before the observer is told of the
    // message after it: OpenSSL refuses a chain without tracing that message (measured with curl 8.24.0, STD-549, ADR-1998).
    private void VerifyServerCertificatesBefore(HandshakeType type)
    {
        if (certificateAwaitsVerification && StepOf(type) > Step.CertificateStatus && VerifyServerCertificates() is { } alert)
        {
            Fail(alert);
        }
    }

    private static Step StepOf(HandshakeType type) => type switch
    {
        HandshakeType.Certificate => Step.Certificate,
        HandshakeType.CertificateStatus => Step.CertificateStatus,
        HandshakeType.ServerKeyExchange => Step.ServerKeyExchange,
        HandshakeType.CertificateRequest => Step.CertificateRequest,
        HandshakeType.ServerHelloDone => Step.ServerHelloDone,
        _ => Step.ServerHello,
    };

    private bool CanFollow(Step step)
    {
        if (step <= lastStep || !IsPermitted(step))
        {
            return false;
        }

        for (Step skipped = lastStep + 1; skipped < step; skipped++)
        {
            if (IsRequired(skipped))
            {
                return false;
            }
        }

        return true;
    }

    private bool IsPermitted(Step step) => step switch
    {
        Step.Certificate or Step.CertificateRequest => CipherSuite!.Authentication != Tls12Authentication.Anonymous,
        Step.CertificateStatus => statusExpected,
        Step.ServerKeyExchange => CipherSuite!.KeyExchange != Tls12KeyExchange.Rsa,
        _ => true,
    };

    private bool IsRequired(Step step) => step switch
    {
        Step.Certificate => CipherSuite!.Authentication != Tls12Authentication.Anonymous,
        Step.ServerKeyExchange => CipherSuite!.KeyExchange != Tls12KeyExchange.Rsa,
        _ => false,
    };

    private TlsAlertDescription? ReceiveCertificate(byte[] body)
    {
        TlsDecodeResult<Tls12CertificateMessage> decoded = Tls12CertificateMessage.Decode(body);
        if (!decoded.Succeeded)
        {
            return decoded.Alert;
        }

        if (decoded.Value.CertificateList.Count == 0)
        {
            return TlsAlertDescription.DecodeError;
        }

        if (decoded.Value.CertificateList.Any(CertificateDer.HasBytesAfterIt))
        {
            certificateLengthMismatched = true;
            return TlsAlertDescription.DecodeError;
        }

        ServerCertificates = decoded.Value.CertificateList;
        return ReadServerKey();
    }

    private TlsAlertDescription? ReadServerKey()
    {
        serverKey = TlsCertificatePublicKey.Read(ServerCertificates[0]);
        if (serverKey is null)
        {
            return TlsAlertDescription.BadCertificate;
        }

        certificateAwaitsVerification = true;
        return KeyOidsFor(CipherSuite!.Authentication).Contains(serverKey.AlgorithmOid) ? null : TlsAlertDescription.HandshakeFailure;
    }

    /// <summary>Returns the certificate key algorithms a suite's authentication accepts.</summary>
    private static string[] KeyOidsFor(Tls12Authentication authentication) => authentication switch
    {
        Tls12Authentication.Rsa => RsaKeyOids,
        Tls12Authentication.Dss => DsaKeyOids,
        _ => EcdsaKeyOids,
    };

    private TlsAlertDescription? VerifyServerCertificates()
    {
        certificateAwaitsVerification = false;
        ServerCertificateVerdict verdict = verifier.Verify(new ServerCertificateChain(ServerCertificates, settings.ServerName, OcspResponse)
        {
            ProtocolVersion = (ushort)Version!.Value,
            CipherSuite = CipherSuite!.Code,
            ApplicationProtocol = ApplicationProtocol,
        });
        if (verdict.IsAccepted)
        {
            return CheckCertificateStatus();
        }

        certificateRejection = verdict.Rejection;
        return verdict.Alert;
    }

    /// <summary>With <c>--cert-status</c>, checks the CertificateStatus response, or its absence, once the verifier has accepted the chain.</summary>
    private TlsAlertDescription? CheckCertificateStatus()
    {
        if (!settings.RequestOcspStatus)
        {
            return null;
        }

        CertificateStatus = OcspStapleVerifier.Verify(OcspResponse, ServerCertificates, settings.TimeProvider.GetUtcNow());
        if (CertificateStatus.IsGood || settings.DefersCertificateStatusRejection)
        {
            return null;
        }

        certificateStatusRejection = CertificateStatus;
        return TlsAlertDescription.BadCertificateStatusResponse;
    }

    private TlsAlertDescription? ReceiveCertificateStatus(byte[] body)
    {
        TlsDecodeResult<byte[]> decoded = StatusRequestExtension.DecodeOcspResponse(body);
        OcspResponse = decoded.Succeeded ? decoded.Value : null;
        return Refuse(decoded);
    }

    private TlsAlertDescription? ReceiveServerKeyExchange(byte[] body)
    {
        bool signed = CipherSuite!.Authentication != Tls12Authentication.Anonymous;
        TlsDecodeResult<Tls12ServerKeyExchange> decoded =
            Tls12ServerKeyExchange.Decode(body, CipherSuite.KeyExchange, signed, Version == TlsProtocolVersion.Tls12, settings.SupportedGroups);
        if (!decoded.Succeeded)
        {
            return Refuse(decoded);
        }

        Tls12ServerKeyExchange message = decoded.Value;
        if (BreaksSuiteB(message))
        {
            readFault = TlsReadFault.WrongCurve;
            return TlsAlertDescription.IllegalParameter;
        }

        TlsAlertDescription? alert = signed ? CheckServerKeyExchangeSignature(message) : null;
        return alert ?? message.Parameters switch
        {
            Tls12EcdheParameters ecdhe => AgreeEcdhe(ecdhe),
            _ => AgreeDhe((Tls12DheParameters)message.Parameters),
        };
    }

    private bool BreaksSuiteB(Tls12ServerKeyExchange message) =>
        settings.HoldsCurvesToSuiteB && !UsesSuiteBCurve((Tls12EcdheParameters)message.Parameters);

    // Suite B offers only its two ECDSA suites, so the parameters are ECDHE ones; the AES-256 suite is P-384's.
    private bool UsesSuiteBCurve(Tls12EcdheParameters parameters)
    {
        (ushort group, string curveOid) = CipherSuite!.UsesSha384Prf
            ? (TlsNamedGroup.Secp384r1, "1.3.132.0.34")
            : (TlsNamedGroup.Secp256r1, "1.2.840.10045.3.1.7");
        return parameters.NamedGroup == group && serverKey!.CurveOid == curveOid;
    }

    private TlsAlertDescription? CheckServerKeyExchangeSignature(Tls12ServerKeyExchange message)
    {
        TlsSignatureRule? rule = Version == TlsProtocolVersion.Tls12
            ? FindOfferedRule(message.SignatureAlgorithm!.Value)
            : TlsSignatureScheme.FindLegacyRule(serverKey!.AlgorithmOid);
        TlsAlertDescription? alert = serverKey!.VerifySignature(rule, message.BuildSignedContent(clientHello!.Random, serverRandom), message.Signature!);
        refusedSignature = TlsRefusedSignature.Behind(alert, serverKey, rule, message.Signature!);
        if (alert is null)
        {
            PeerSignatureScheme = message.SignatureAlgorithm;
            PeerSignatureKeyAlgorithmOid = serverKey.AlgorithmOid;
        }

        return alert;
    }

    private TlsSignatureRule? FindOfferedRule(ushort scheme) =>
        settings.SignatureAlgorithms.Contains(scheme) ? TlsSignatureScheme.FindTls12Rule(scheme) : null;

    private TlsAlertDescription? AgreeEcdhe(Tls12EcdheParameters parameters)
    {
        using Tls13KeyShare share = random.CreateKeyShare(parameters.NamedGroup);
        byte[]? sharedSecret = share.ComputeSharedSecret(parameters.PublicKey);
        if (sharedSecret is null)
        {
            return TlsAlertDescription.IllegalParameter;
        }

        NegotiatedGroup = parameters.NamedGroup;
        preMasterSecret = sharedSecret;
        clientExchangeKeys = share.PublicKey;
        return null;
    }

    private TlsAlertDescription? AgreeDhe(Tls12DheParameters parameters)
    {
        if (!FiniteFieldDiffieHellmanGroup.TryCreate(parameters.Prime, parameters.Generator, out FiniteFieldDiffieHellmanGroup? group))
        {
            return TlsAlertDescription.IllegalParameter;
        }

        if (new BigInteger(group.Prime, isUnsigned: true, isBigEndian: true).GetBitLength() < settings.MinimumDhPrimeBits)
        {
            dhePrimeTooSmall = true;
            return TlsAlertDescription.HandshakeFailure;
        }

        byte[] exponent = new byte[Math.Min(FiniteFieldDiffieHellman.GeneratedExponentLength, group.PrimeLength - 1)];
        random.Fill(exponent);
        exponent[0] |= 0x80;
        using FiniteFieldDiffieHellman key = new(group, exponent);
        CryptographicOperations.ZeroMemory(exponent);
        byte[] sharedSecret = new byte[group.PrimeLength];
        // A composite "prime" (p = q^2 with Ys = q) can make Z zero; a zero Z is refused like an invalid Ys.
        int firstNonZero = key.TryComputeSharedSecret(parameters.PublicValue, sharedSecret) ? Array.FindIndex(sharedSecret, value => value != 0) : -1;
        if (firstNonZero < 0)
        {
            return TlsAlertDescription.IllegalParameter;
        }

        clientExchangeKeys = new byte[group.PrimeLength];
        key.ComputePublicValue(clientExchangeKeys);

        // RFC 5246 section 8.1.2: the pre-master secret is Z with its leading zero bytes stripped.
        preMasterSecret = sharedSecret[firstNonZero..];
        return null;
    }

    private TlsAlertDescription? ReceiveCertificateRequest(byte[] body)
    {
        TlsDecodeResult<Tls12CertificateRequest> decoded = Tls12CertificateRequest.Decode(body, Version == TlsProtocolVersion.Tls12);
        certificateRequest = decoded.Succeeded ? decoded.Value : null;
        return Refuse(decoded);
    }

    private TlsAlertDescription? ReceiveServerHelloDone(List<Tls12OutgoingMessage> output)
    {
        if (!PrepareRsaKeyExchange())
        {
            return TlsAlertDescription.BadCertificate;
        }

        ClientSignature? signature = certificateRequest is null ? null : SendClientCertificate(output);
        if (clientCertificateChainRefused)
        {
            return TlsAlertDescription.InternalError;
        }

        Send(new Tls12ClientKeyExchange(CipherSuite!.KeyExchange, clientExchangeKeys).Encode(), output);
        masterSecret = ComputeMasterSecret();
        if (!TrySendCertificateVerify(signature, output))
        {
            return TlsAlertDescription.InternalError;
        }

        InstallKeys();
        SendChangeCipherSpecAndFinished(output);
        AwaitServerFinish();
        return null;
    }

    /// <summary>After the client's Finished, or a resumed ServerHello: a promised NewSessionTicket, else the server's ChangeCipherSpec.</summary>
    private void AwaitServerFinish() => state = ticketExpected ? State.WaitNewSessionTicket : State.WaitChangeCipherSpec;

    /// <summary>For RSA key exchange, encrypts the pre-master secret; ECDHE and DHE agreed theirs at the ServerKeyExchange.</summary>
    private bool PrepareRsaKeyExchange() => CipherSuite!.KeyExchange != Tls12KeyExchange.Rsa || EncryptPreMasterSecret();

    private bool EncryptPreMasterSecret()
    {
        // RFC 5246 section 7.4.7.1: the offered version, then 46 random bytes.
        byte[] secret = new byte[PreMasterSecretLength];
        secret[0] = (byte)((ushort)settings.MaximumVersion >> 8);
        secret[1] = (byte)settings.MaximumVersion;
        random.Fill(secret.AsSpan(2));
        byte[]? encrypted = serverKey!.EncryptPkcs1(secret, settings.MinimumRsaKeyExchangeBits);
        preMasterSecret = secret;
        clientExchangeKeys = encrypted ?? [];
        return encrypted is not null;
    }

    private ClientSignature? SendClientCertificate(List<Tls12OutgoingMessage> output)
    {
        TlsClientCertificate? certificate = settings.ClientCertificateChooser is { } choose
            ? choose(certificateRequest!.CertificateAuthorities)
            : settings.ClientCertificate;
        ClientSignature? signature = certificate is null ? null : ChooseClientSignature(certificate.SigningKey);
        if (signature is not null && certificate!.IsChainRefused)
        {
            clientCertificateChainRefused = true;
            return null;
        }

        // RFC 5246 section 7.4.6: with no suitable certificate the client sends an empty one and no CertificateVerify.
        Send(new Tls12CertificateMessage(signature is null ? [] : certificate!.CertificateChain).Encode(), output);
        presentedCertificate = certificate;
        ClientCertificateSent = signature is not null;
        return signature;
    }

    private ClientSignature? ChooseClientSignature(TlsSigningKey key)
    {
        if (Version != TlsProtocolVersion.Tls12)
        {
            TlsSignatureRule? legacyRule = TlsSignatureScheme.LegacyRules.FirstOrDefault(key.CanSign);
            return legacyRule is null ? null : new ClientSignature(legacyRule, null);
        }

        ushort scheme = certificateRequest!.SignatureAlgorithms!.FirstOrDefault(offered => key.CanSign(FindOfferedRule(offered)));
        return scheme == 0 ? null : new ClientSignature(TlsSignatureScheme.FindTls12Rule(scheme)!, scheme);
    }

    /// <summary>Sends the CertificateVerify that goes with a certificate, if one was sent; false, with nothing sent, when its key asks for a longer salt than TLS's.</summary>
    private bool TrySendCertificateVerify(ClientSignature? signature, List<Tls12OutgoingMessage> output)
    {
        if (signature is null)
        {
            return true;
        }

        TlsSigningKey key = presentedCertificate!.SigningKey;
        if (key.RequiresLongerSaltThan(signature.Rule))
        {
            clientKeyRequiresLongerSalt = true;
            return false;
        }

        // RFC 5246 section 7.4.8: the signature covers every handshake message so far.
        byte[] content = [.. transcript];
        Send(new Tls12CertificateVerify(signature.Scheme, key.SignByRule(signature.Rule, content)).Encode(), output);
        return true;
    }

    private byte[] ComputeMasterSecret()
    {
        TlsPrf prf = Prf;
        byte[] secret = ExtendedMasterSecret
            ? prf.ComputeExtendedMasterSecret(preMasterSecret, prf.HashHandshake(CollectionsMarshal.AsSpan(transcript)))
            : prf.ComputeMasterSecret(preMasterSecret, clientHello!.Random, serverRandom);
        CryptographicOperations.ZeroMemory(preMasterSecret);
        return secret;
    }

    private void InstallKeys()
    {
        RecordProtection = CipherSuite!.RecordProtectionFor(Version!.Value, encryptThenMac);
        byte[] keyBlock = Prf.ComputeKeyBlock(masterSecret, serverRandom, clientHello!.Random, RecordProtection.KeyBlockLength);
        KeyBlock = Tls12KeyBlock.Partition(RecordProtection, keyBlock);
        settings.KeyLog?.Append("CLIENT_RANDOM", clientHello.Random, masterSecret);
    }

    private void SendChangeCipherSpecAndFinished(List<Tls12OutgoingMessage> output)
    {
        output.Add(Tls12OutgoingMessage.ChangeCipherSpec);
        ClientVerifyData = Prf.ComputeClientVerifyData(masterSecret, Prf.HashHandshake(CollectionsMarshal.AsSpan(transcript)));
        Send(new Finished(ClientVerifyData).Encode(), output);
    }

    private TlsAlertDescription? ReceiveNewSessionTicket(byte[] body)
    {
        TlsDecodeResult<Tls12NewSessionTicket> decoded = Tls12NewSessionTicket.Decode(body);
        if (!decoded.Succeeded)
        {
            return decoded.Alert;
        }

        // RFC 5077 section 3.3: an empty ticket means the server gives none, so OpenSSL ignores it.
        newTicket = decoded.Value.Ticket.Length > 0 ? decoded.Value : null;
        state = State.WaitChangeCipherSpec;
        return null;
    }

    private TlsAlertDescription? ReceiveFinished(byte[] body, byte[] encoded, List<Tls12OutgoingMessage> output)
    {
        byte[] expected = Prf.ComputeServerVerifyData(masterSecret, Prf.HashHandshake(CollectionsMarshal.AsSpan(transcript)));
        if (body.Length != expected.Length)
        {
            readFault = TlsReadFault.BadDigestLength;
            return TlsAlertDescription.DecodeError;
        }

        if (!CryptographicOperations.FixedTimeEquals(expected, body))
        {
            readFault = TlsReadFault.DigestCheckFailed;
            return TlsAlertDescription.DecryptError;
        }

        ServerVerifyData = expected;
        transcript.AddRange(encoded);
        if (IsResumed)
        {
            SendChangeCipherSpecAndFinished(output);
        }

        Session = BuildSession();
        state = State.Connected;
        return null;
    }

    private Tls12Session BuildSession()
    {
        // A resumed session keeps its ticket unless the server issued a new one.
        Tls12NewSessionTicket? ticket = newTicket ?? ResumedTicket();
        return new Tls12Session(Version!.Value, CipherSuite!.Code, serverSessionId, ticket?.Ticket, ticket?.LifetimeHint ?? 0, masterSecret, ExtendedMasterSecret);
    }

    private Tls12NewSessionTicket? ResumedTicket()
    {
        Tls12Session? resumed = IsResumed ? settings.SessionToResume : null;
        return resumed?.Ticket is { } ticket ? new Tls12NewSessionTicket(resumed.TicketLifetimeHint, ticket) : null;
    }

    private void Send(byte[] message, List<Tls12OutgoingMessage> output)
    {
        transcript.AddRange(message);
        output.Add(new Tls12OutgoingMessage(TlsContentType.Handshake, message));
    }

    private Tls12HandshakeOutput Build(List<Tls12OutgoingMessage> output) => new(output, IsComplete, Failure);

    // OpenSSL calls fields that do not add up to the message a length mismatch, unless it names something closer.
    private TlsAlertDescription? Refuse<T>(TlsDecodeResult<T> decoded)
    {
        readFault = decoded.ReadFault ?? (decoded.Alert == TlsAlertDescription.DecodeError ? TlsReadFault.LengthMismatch : null);
        return decoded.Alert;
    }

    private void Fail(TlsAlertDescription alert)
    {
        state = State.Failed;
        Failure = new TlsHandshakeFailure(alert, certificateRejection) { CertificateStatusRejection = certificateStatusRejection, ServerChoseVersionBelowMinimum = serverChoseVersionBelowMinimum, ClientCertificateChainRefused = clientCertificateChainRefused, ClientKeyRequiresLongerSalt = clientKeyRequiresLongerSalt, DhePrimeTooSmall = dhePrimeTooSmall, MessageRefusedByHeader = messageRefusedByHeader, CertificateLengthMismatched = certificateLengthMismatched, ReadFault = readFault, RefusedSignature = refusedSignature };
    }

    /// <summary>The rule the client's CertificateVerify signs by, and the scheme it names in TLS 1.2.</summary>
    private sealed record ClientSignature(TlsSignatureRule Rule, ushort? Scheme);
}
