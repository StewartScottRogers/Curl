using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using State = Curl.Tls.Tls13ClientHandshakeState;

namespace Curl.Tls;

/// <summary>
/// The TLS 1.3 client handshake (RFC 8446) as a message-level state machine with no I/O
/// (ADR-0140): handshake bytes go in at an encryption level, and each step returns the
/// bytes to send at each level, the traffic secrets that now apply, and completion or a
/// typed failure. QUIC drives it with CRYPTO frames (RFC 9001 section 4.1); over TCP the
/// record layer drives it. Covers the full handshake with a HelloRetryRequest, key shares
/// on X25519, the NIST curves and the finite-field groups, CertificateVerify with RSA-PSS,
/// ECDSA and Ed25519, the server Finished check, and an optional client certificate, asked
/// for during the handshake or, once <c>post_handshake_auth</c> was offered, after it (RFC
/// 8446 section 4.6.2); the server's chain, decompressed first when it arrives as a
/// CompressedCertificate (RFC 8879), goes to <see cref="IServerCertificateVerifier" />.
/// With <see cref="Tls13ClientSettings.EncryptedClientHelloConfigs" /> it offers Encrypted
/// Client Hello (RFC 9849), or GREASE with <see cref="Tls13ClientSettings.SendEncryptedClientHelloGrease" />.
/// </summary>
public sealed class Tls13ClientHandshake : IDisposable
{
    /// <summary>
    /// The most tickets <see cref="ReceivedTickets" /> and <see cref="ReceivedSessions" /> hold; a newer one takes the
    /// oldest one's place, so a server that sends them without end does not fill memory (BL-7302).
    /// </summary>
    public const int MaximumTicketsKept = 16;

    private static readonly TlsExtensionType[] RetryRequestExtensions =
        [TlsExtensionType.KeyShare, TlsExtensionType.SupportedVersions, TlsExtensionType.Cookie];

    private static readonly TlsExtensionType[] RetryRequestExtensionsWithEch =
        [TlsExtensionType.KeyShare, TlsExtensionType.SupportedVersions, TlsExtensionType.Cookie, TlsExtensionType.EncryptedClientHello];

    private static readonly TlsExtensionType[] ServerHelloExtensions = [TlsExtensionType.KeyShare, TlsExtensionType.SupportedVersions];

    private static readonly TlsExtensionType[] ResumedServerHelloExtensions =
        [TlsExtensionType.KeyShare, TlsExtensionType.SupportedVersions, TlsExtensionType.PreSharedKey];

    private static readonly TlsExtensionType[] ForbiddenInEncryptedExtensions =
    [
        TlsExtensionType.StatusRequest,
        TlsExtensionType.EcPointFormats,
        TlsExtensionType.SignatureAlgorithms,
        TlsExtensionType.Padding,
        TlsExtensionType.EncryptThenMac,
        TlsExtensionType.ExtendedMasterSecret,
        TlsExtensionType.CompressCertificate,
        TlsExtensionType.PreSharedKey,
        TlsExtensionType.SupportedVersions,
        TlsExtensionType.Cookie,
        TlsExtensionType.PskKeyExchangeModes,
        TlsExtensionType.CertificateAuthorities,
        TlsExtensionType.PostHandshakeAuth,
        TlsExtensionType.SignatureAlgorithmsCert,
        TlsExtensionType.KeyShare,
    ];

    private readonly Tls13ClientSettings settings;
    private readonly ITlsRandomSource random;
    private readonly IServerCertificateVerifier verifier;
    private readonly List<byte> received = [];
    private readonly List<NewSessionTicket> tickets = [];
    private readonly List<TlsSessionRecord> sessions = [];
    private List<Tls13KeyShare> shares = [];
    private TlsSessionRecord? offeredSession;
    private Tls13PskOffer? pskOffer;
    private byte[] sessionEarlySecret = [];
    private Tls13ClientHelloBuilder? helloBuilder;
    private ClientHello? clientHello;
    private ClientHello? transcriptHello;
    private byte[] clientHelloBytes = [];
    private EchClientHello? ech;
    private TlsExtension? echGrease;
    private State state = State.Start;
    private bool retried;
    private TranscriptHash? transcript;
    private byte[] clientHandshakeTrafficSecret = [];
    private byte[] serverHandshakeTrafficSecret = [];
    private byte[] masterSecret = [];
    private byte[] clientApplicationTrafficSecret = [];
    private TlsCertificatePublicKey? serverKey;
    private IReadOnlyList<ushort>? requestedSchemes;
    private IReadOnlyList<byte[]> requestedAuthorities = [];
    private byte[] certificateRequestContext = [];
    private object? certificateRejection;
    private OcspStapleOutcome? certificateStatusRejection;
    private byte[]? undecodableOcspResponse;
    private bool extensionMisplaced;
    private bool clientCertificateChainRefused;
    private bool clientKeyRequiresLongerSalt;
    private bool messageRefusedByHeader;
    private bool certificateLengthMismatched;
    private TlsReadFault? readFault;
    private TlsRefusedSignature? refusedSignature;

    /// <summary>Creates a handshake that has not started.</summary>
    /// <param name="settings">What to offer and present.</param>
    /// <param name="random">Where the hello random, session ID and key shares come from.</param>
    /// <param name="verifier">Verifies the server's certificate chain.</param>
    /// <exception cref="ArgumentException">The settings cannot drive a handshake.</exception>
    public Tls13ClientHandshake(Tls13ClientSettings settings, ITlsRandomSource random, IServerCertificateVerifier verifier)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(verifier);
        settings.Validate();
        this.settings = settings;
        this.random = random;
        this.verifier = verifier;
    }

    /// <summary>
    /// Gets or sets what is handed each whole handshake message received, header included,
    /// before the handshake acts on it; a connection sets it to tell its <see cref="TlsHandshakeMessageObserver" />.
    /// </summary>
    internal Action<byte[]>? MessageReceived { get; set; }

    /// <summary>Gets a value indicating whether the handshake has completed.</summary>
    public bool IsComplete => state == State.Connected;

    /// <summary>Gets a value indicating whether the server has sent part of a handshake message whose rest has not arrived.</summary>
    public bool HoldsPartialMessage => received.Count > 0;

    /// <summary>Gets why the handshake failed, or <see langword="null" /> while it has not.</summary>
    public TlsHandshakeFailure? Failure { get; private set; }

    /// <summary>Gets the cipher suite the server chose, once its ServerHello or HelloRetryRequest has arrived.</summary>
    public Tls13CipherSuite? CipherSuite { get; private set; }

    /// <summary>Gets the group of the key exchange, once the ServerHello has arrived.</summary>
    public ushort? NegotiatedGroup { get; private set; }

    /// <summary>Gets the signature scheme the server signed its CertificateVerify with, once that signature has verified; <see langword="null" /> on a resumed handshake.</summary>
    public ushort? PeerSignatureScheme { get; private set; }

    /// <summary>Gets the algorithm OID of the server certificates public key behind <see cref="PeerSignatureScheme" />, once the CertificateVerify signature has verified.</summary>
    public string? PeerSignatureKeyAlgorithmOid { get; private set; }

    /// <summary>Gets the ALPN protocol the server chose, or <see langword="null" /> when it chose none.</summary>
    public string? ApplicationProtocol { get; private set; }

    /// <summary>
    /// Gets the data of the server's <c>quic_transport_parameters</c> extension (RFC 9001
    /// section 8.2) once its EncryptedExtensions has arrived, or <see langword="null" /> when
    /// it sent none. QUIC (<c>Curl.Quic</c>) decodes and checks them.
    /// </summary>
    public byte[]? ServerQuicTransportParameters { get; private set; }

    /// <summary>Gets the server's DER certificates, leaf first, once its Certificate has arrived.</summary>
    public IReadOnlyList<byte[]> ServerCertificates { get; private set; } = [];

    /// <summary>
    /// Gets the outcome of the stapled OCSP response check, once the verifier has accepted
    /// the server's Certificate, when <see cref="Tls13ClientSettings.RequestOcspStatus" />
    /// asks for one; otherwise <see langword="null" />.
    /// </summary>
    public OcspStapleOutcome? CertificateStatus { get; private set; }

    /// <summary>Gets the DER OCSP response the server stapled to its certificate, or <see langword="null" />.</summary>
    public byte[]? OcspResponse { get; private set; }

    /// <summary>Gets a value indicating whether the server sent a CertificateRequest, during the handshake or after it.</summary>
    public bool ClientCertificateRequested => requestedSchemes is not null;

    /// <summary>Gets a value indicating whether the client answered a CertificateRequest, during the handshake or after it, with a certificate and CertificateVerify.</summary>
    public bool ClientCertificateSent { get; private set; }

    /// <summary>Gets <c>exporter_master_secret</c>, once the server's Finished has been checked.</summary>
    public byte[]? ExporterMasterSecret { get; private set; }

    /// <summary>Gets <c>resumption_master_secret</c>, once the client's Finished has been sent.</summary>
    public byte[]? ResumptionMasterSecret { get; private set; }

    /// <summary>Gets the newest NewSessionTicket messages received after the handshake, at most <see cref="MaximumTicketsKept" />, in order.</summary>
    public IReadOnlyList<NewSessionTicket> ReceivedTickets => tickets;

    /// <summary>Gets how many NewSessionTicket messages were received, those no longer kept included.</summary>
    public long ReceivedTicketCount { get; private set; }

    /// <summary>Gets how many well-formed CertificateRequest messages were received after the handshake (RFC 8446 section 4.6.2).</summary>
    public long PostHandshakeCertificateRequestCount { get; private set; }

    /// <summary>
    /// Gets a session record for each ticket in <see cref="ReceivedTickets" />, in order: the ticket, its
    /// resumption PSK (RFC 8446 section 4.6.1), its lifetime, age add and early data limit,
    /// the suite, group, host name, ALPN protocol and server certificate, and when it arrived
    /// by <see cref="Tls13ClientSettings.TimeProvider" />. Any of them resumes through
    /// <see cref="Tls13ClientSettings.ResumptionSession" />.
    /// </summary>
    public IReadOnlyList<TlsSessionRecord> ReceivedSessions => sessions;

    /// <summary>
    /// Gets or sets what is handed the session record of each NewSessionTicket from now on, as it is received and once it is in
    /// <see cref="ReceivedSessions" />. It runs on the thread that reads the connection.
    /// </summary>
    public Action<TlsSessionRecord>? SessionReceived { get; set; }

    /// <summary>Gets a value indicating whether the server accepted the offered ticket, once its ServerHello has arrived: no Certificate or CertificateVerify follows.</summary>
    public bool IsResumed { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the first ClientHello offered 0-RTT early data. From
    /// <see cref="Start" /> on, the caller may send up to <see cref="MaxEarlyDataSize" /> bytes
    /// at <see cref="TlsEncryptionLevel.EarlyData" /> under <see cref="EarlyDataCipherSuite" />.
    /// </summary>
    public bool EarlyDataOffered { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the server accepted the early data, once its
    /// EncryptedExtensions has arrived. When it did not, the server discarded it, and the
    /// caller sends it again as application data after the handshake.
    /// </summary>
    public bool EarlyDataAccepted { get; private set; }

    /// <summary>Gets the most early data the offered ticket allows, in bytes, or zero when no early data was offered.</summary>
    public uint MaxEarlyDataSize => EarlyDataOffered ? offeredSession!.MaxEarlyDataSize : 0;

    /// <summary>Gets the suite that protects early data (the resumed session's), or <see langword="null" /> when no early data was offered.</summary>
    public Tls13CipherSuite? EarlyDataCipherSuite => EarlyDataOffered ? Tls13CipherSuite.Find(offeredSession!.CipherSuite) : null;

    /// <summary>
    /// Gets a value indicating whether the ClientHello offered Encrypted Client Hello to the
    /// supported config of <see cref="Tls13ClientSettings.EncryptedClientHelloConfigs" /> (RFC
    /// 9849); a GREASE extension is not an offer.
    /// </summary>
    public bool EncryptedClientHelloOffered => ech is not null;

    /// <summary>
    /// Gets a value indicating whether the server confirmed, in its ServerHello, that it took
    /// the inner ClientHello. When it answered the outer one instead, the server's chain is
    /// verified for the config's public name and, once its Finished checks out, the handshake
    /// fails with <see cref="TlsAlertDescription.EchRequired" />.
    /// </summary>
    public bool EncryptedClientHelloAccepted => ech?.Accepted == true;

    /// <summary>
    /// Gets the <c>retry_configs</c> a server that rejected Encrypted Client Hello, or answered GREASE, sent in its
    /// EncryptedExtensions, for a retry on a new connection (RFC 9849 section 6.1.6), or
    /// <see langword="null" /> when it sent none. Those sent in answer to GREASE are kept too,
    /// since curl traces them (BL-1171).
    /// </summary>
    public EchConfigList? EncryptedClientHelloRetryConfigs { get; private set; }

    /// <summary>Gets the last ClientHello <see cref="Start" /> or a HelloRetryRequest sent, or <see langword="null" /> before the start.</summary>
    internal ClientHello? SentClientHello => clientHello;

    private TranscriptHash Transcript => transcript!;

    private Tls13KeySchedule Schedule => CipherSuite!.KeySchedule;

    private Tls13KeySchedule SessionSchedule => Tls13CipherSuite.Find(offeredSession!.CipherSuite)!.KeySchedule;

    private TlsEncryptionLevel ExpectedLevel => state switch
    {
        State.WaitServerHello => TlsEncryptionLevel.Initial,
        State.Connected => TlsEncryptionLevel.Application,
        _ => TlsEncryptionLevel.Handshake,
    };

    /// <summary>
    /// Starts the handshake: builds the ClientHello to send at the Initial level, offering
    /// <see cref="Tls13ClientSettings.ResumptionSession" /> when it can be resumed (with an ECH
    /// offer, in the inner hello), and with early data offered installs
    /// <c>client_early_traffic_secret</c>, over the inner hello with an ECH offer, for writing
    /// at the <see cref="TlsEncryptionLevel.EarlyData" /> level.
    /// </summary>
    /// <returns>The ClientHello to send, and the early traffic secret when early data is offered.</returns>
    /// <exception cref="InvalidOperationException">The handshake has already started.</exception>
    public Tls13HandshakeOutput Start()
    {
        if (state != State.Start)
        {
            throw new InvalidOperationException("The handshake has already started.");
        }

        byte[] clientRandom = new byte[ClientHello.RandomLength];
        random.Fill(clientRandom);
        byte[] legacySessionId = LegacySessionIdToOffer();
        helloBuilder = new Tls13ClientHelloBuilder(settings, clientRandom, legacySessionId);
        shares = [.. settings.KeyShareGroups.Select(random.CreateKeyShare)];
        PrepareEncryptedClientHello(clientRandom, legacySessionId);
        OfferSession(settings.TimeProvider.GetUtcNow());
        Tls13HandshakeOutputBuilder output = new();
        SendClientHello(null, output);
        if (EarlyDataOffered)
        {
            byte[] clientHelloHash = CryptographicOperations.HashData(SessionSchedule.HashAlgorithm, clientHelloBytes);
            byte[] clientEarlyTrafficSecret = SessionSchedule.DeriveClientEarlyTrafficSecret(sessionEarlySecret, clientHelloHash);
            LogSecret("CLIENT_EARLY_TRAFFIC_SECRET", clientEarlyTrafficSecret);
            output.Install(TlsEncryptionLevel.EarlyData, TlsTrafficDirection.Write, clientEarlyTrafficSecret);
        }

        state = State.WaitServerHello;
        return output.Build(false, null);
    }

    // The ID of a TLS 1.2 session offered beside TLS 1.3 without a ticket; else a random one, whose echo by a TLS 1.2
    // server tells that it accepted the session's ticket (RFC 5077 section 3.4).
    private byte[] LegacySessionIdToOffer()
    {
        Tls12Session? session = settings.LowerVersions?.SessionToResume;
        if (session is { IsResumedById: true })
        {
            return session.SessionId;
        }

        byte[] randomId = new byte[settings.SendLegacySessionId || session is not null ? 32 : 0];
        random.Fill(randomId);
        return randomId;
    }

    /// <summary>
    /// Takes handshake bytes the server sent at <paramref name="level" />: any number of
    /// whole or partial messages. A message split across calls is held until it is whole.
    /// After a failure every call returns the same failure and nothing else.
    /// </summary>
    /// <param name="level">The encryption level the bytes arrived at.</param>
    /// <param name="bytes">The handshake bytes.</param>
    /// <returns>What to send and install, and whether the handshake completed or failed.</returns>
    /// <exception cref="InvalidOperationException"><see cref="Start" /> has not been called.</exception>
    public Tls13HandshakeOutput Receive(TlsEncryptionLevel level, ReadOnlySpan<byte> bytes)
    {
        if (state == State.Start)
        {
            throw new InvalidOperationException("Start the handshake before passing it the server's bytes.");
        }

        Tls13HandshakeOutputBuilder output = new();
        if (state != State.Failed)
        {
            ReceiveAtLevel(level, bytes, output);
        }

        return output.Build(IsComplete, Failure);
    }

    /// <summary>
    /// Moves <c>client_application_traffic_secret_N</c> on to N+1 (RFC 8446 section 7.2) as
    /// the client sends a KeyUpdate, and returns it; a later post-handshake Finished is keyed
    /// from the secret in force (section 4.4).
    /// </summary>
    /// <returns>The next client application traffic secret.</returns>
    internal byte[] AdvanceClientApplicationTrafficSecret() =>
        clientApplicationTrafficSecret = Schedule.DeriveNextApplicationTrafficSecret(clientApplicationTrafficSecret);

    /// <inheritdoc />
    public void Dispose()
    {
        DisposeShares();
        ech?.Dispose();
        transcript?.Dispose();
    }

    private static byte[]? FindExtension(IReadOnlyList<TlsExtension> extensions, TlsExtensionType type) =>
        extensions.FirstOrDefault(extension => extension.Type == type)?.Data;

    private static TlsAlertDescription? CheckExtensionTypes(IReadOnlyList<TlsExtension> extensions, TlsExtensionType[] allowed) =>
        extensions.All(extension => allowed.Contains(extension.Type)) ? null : TlsAlertDescription.UnsupportedExtension;

    private static bool HasDowngradeSentinel(byte[] serverRandom) =>
        serverRandom.AsSpan(24, 7).SequenceEqual("DOWNGRD"u8) && serverRandom[31] <= 1;

    private static TlsAlertDescription? DecodeRetryCookie(byte[]? data, out byte[]? cookie)
    {
        cookie = null;
        if (data is null)
        {
            return null;
        }

        TlsDecodeResult<byte[]> decoded = CookieExtension.Decode(data);
        cookie = decoded.Succeeded ? decoded.Value : null;
        return decoded.Alert;
    }

    private void ReceiveAtLevel(TlsEncryptionLevel level, ReadOnlySpan<byte> bytes, Tls13HandshakeOutputBuilder output)
    {
        if (level != ExpectedLevel)
        {
            Fail(TlsAlertDescription.UnexpectedMessage);
            return;
        }

        received.AddRange(bytes);
        while (state != State.Failed && TryReadMessage(out HandshakeMessage? message, out byte[] encoded))
        {
            MessageReceived?.Invoke(encoded);
            ReceiveMessage(level, message!, encoded, output);
        }
    }

    private void ReceiveMessage(TlsEncryptionLevel level, HandshakeMessage message, byte[] encoded, Tls13HandshakeOutputBuilder output)
    {
        TlsAlertDescription? alert = Dispatch(message.Type, message.Body, encoded, output);

        // RFC 8446 section 5.1: a handshake message may not span a change of keys.
        bool bytesSpanKeyChange = received.Count > 0 && ExpectedLevel != level;
        if (alert is null && bytesSpanKeyChange)
        {
            alert = TlsAlertDescription.UnexpectedMessage;
        }

        if (alert is { } description)
        {
            Fail(description);
        }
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
    /// <param name="type">The type the header names.</param>
    /// <param name="length">The body length the header names.</param>
    /// <returns><see langword="null" /> to read the message, or the alert to refuse it with.</returns>
    internal TlsAlertDescription? RefusalOf(HandshakeType type, int length) =>
        type == ExpectedType(type)
            ? HandshakeMessageLimits.RefusalOf(type, length, settings.LongestCertificateBody)
            : TlsAlertDescription.UnexpectedMessage;

    private HandshakeType ExpectedType(HandshakeType arrived) => state switch
    {
        State.WaitServerHello => HandshakeType.ServerHello,
        State.WaitEncryptedExtensions => HandshakeType.EncryptedExtensions,
        State.WaitCertificateOrRequest when arrived == HandshakeType.CertificateRequest => HandshakeType.CertificateRequest,
        State.WaitCertificateOrRequest or State.WaitCertificate => ExpectedCertificateType(arrived),
        State.WaitCertificateVerify => HandshakeType.CertificateVerify,
        State.WaitFinished => HandshakeType.Finished,
        _ => ExpectedPostHandshakeType(arrived),
    };

    /// <summary>
    /// RFC 8446 section 4.6.2: a CertificateRequest may follow the handshake only once <c>post_handshake_auth</c> was offered,
    /// unless <see cref="Tls13ClientSettings.PassesOverUninvitedCertificateRequest" /> passes it over.
    /// </summary>
    private HandshakeType ExpectedPostHandshakeType(HandshakeType arrived) =>
        arrived == HandshakeType.CertificateRequest && (WasOffered(TlsExtensionType.PostHandshakeAuth) || settings.PassesOverUninvitedCertificateRequest)
            ? HandshakeType.CertificateRequest
            : HandshakeType.NewSessionTicket;

    /// <summary>RFC 8879 section 4: a CompressedCertificate may replace the Certificate once <c>compress_certificate</c> was offered.</summary>
    private HandshakeType ExpectedCertificateType(HandshakeType arrived) =>
        arrived == HandshakeType.CompressedCertificate && settings.CertificateCompressionAlgorithms.Count > 0
            ? HandshakeType.CompressedCertificate
            : HandshakeType.Certificate;

    private TlsAlertDescription? Dispatch(HandshakeType type, byte[] body, byte[] encoded, Tls13HandshakeOutputBuilder output) => type switch
    {
        HandshakeType.ServerHello => ReceiveServerHello(body, encoded, output),
        HandshakeType.EncryptedExtensions => ReceiveEncryptedExtensions(body, encoded),
        HandshakeType.CertificateRequest => ReceiveCertificateRequest(body, encoded, output),
        HandshakeType.CompressedCertificate => ReceiveCompressedCertificate(body, encoded),
        _ => DispatchAfterCertificateRequest(type, body, encoded, output),
    };

    private TlsAlertDescription? DispatchAfterCertificateRequest(HandshakeType type, byte[] body, byte[] encoded, Tls13HandshakeOutputBuilder output) => type switch
    {
        HandshakeType.Certificate => ReceiveCertificate(body, encoded),
        HandshakeType.CertificateVerify => ReceiveCertificateVerify(body, encoded),
        HandshakeType.Finished => ReceiveFinished(body, encoded, output),
        _ => ReceiveNewSessionTicket(body),
    };

    private TlsAlertDescription? ReceiveServerHello(byte[] body, byte[] encoded, Tls13HandshakeOutputBuilder output)
    {
        TlsDecodeResult<ServerHello> decoded = ServerHello.Decode(body);
        if (!decoded.Succeeded)
        {
            return Refuse(decoded);
        }

        ServerHello hello = decoded.Value;
        TlsAlertDescription? alert = CheckSelectedVersion(hello) ?? CheckEchoedFields(hello);
        if (alert is not null)
        {
            return alert;
        }

        return hello.IsHelloRetryRequest ? ReceiveHelloRetryRequest(hello, encoded, output) : ReceiveKeyShare(hello, encoded, output);
    }

    private static TlsAlertDescription? CheckSelectedVersion(ServerHello hello)
    {
        byte[]? data = FindExtension(hello.Extensions, TlsExtensionType.SupportedVersions);
        if (data is null)
        {
            // A TLS 1.2 or older ServerHello; with the RFC 8446 section 4.1.3 sentinel it is a downgrade.
            return HasDowngradeSentinel(hello.Random) ? TlsAlertDescription.IllegalParameter : TlsAlertDescription.ProtocolVersion;
        }

        TlsDecodeResult<ushort> selected = SupportedVersionsExtension.DecodeSelected(data);
        if (!selected.Succeeded)
        {
            return selected.Alert;
        }

        return selected.Value == Tls13ClientHelloBuilder.Tls13Version ? null : TlsAlertDescription.IllegalParameter;
    }

    private TlsAlertDescription? CheckEchoedFields(ServerHello hello)
    {
        bool valid = hello.LegacySessionIdEcho.AsSpan().SequenceEqual(clientHello!.LegacySessionId)
            && hello.LegacyCompressionMethod == 0
            && settings.CipherSuites.Contains(hello.CipherSuite)
            && (CipherSuite is null || CipherSuite.Code == hello.CipherSuite);
        return valid ? null : TlsAlertDescription.IllegalParameter;
    }

    private TlsAlertDescription? ReceiveHelloRetryRequest(ServerHello hello, byte[] encoded, Tls13HandshakeOutputBuilder output)
    {
        TlsAlertDescription? alert = retried ? TlsAlertDescription.UnexpectedMessage : CheckExtensionTypes(hello.Extensions, AllowedRetryRequestExtensions());
        if (alert is not null)
        {
            return alert;
        }

        alert = DecodeRetryChanges(hello.Extensions, out ushort? group, out byte[]? cookie) ?? ReceiveEchConfirmation(hello, encoded);
        if (alert is not null)
        {
            return alert;
        }

        Retry(hello.CipherSuite, encoded, group, cookie, output);
        return null;
    }

    private TlsAlertDescription? DecodeRetryChanges(IReadOnlyList<TlsExtension> extensions, out ushort? group, out byte[]? cookie)
    {
        byte[]? keyShareData = FindExtension(extensions, TlsExtensionType.KeyShare);
        byte[]? cookieData = FindExtension(extensions, TlsExtensionType.Cookie);
        TlsAlertDescription? groupAlert = DecodeRetryGroup(keyShareData, out group);
        TlsAlertDescription? cookieAlert = DecodeRetryCookie(cookieData, out cookie);
        bool changesNothing = keyShareData is null && cookieData is null;

        // RFC 8446 section 4.1.4: a HelloRetryRequest that would not change the ClientHello is illegal.
        return changesNothing ? TlsAlertDescription.IllegalParameter : groupAlert ?? cookieAlert;
    }

    private TlsAlertDescription? DecodeRetryGroup(byte[]? data, out ushort? group)
    {
        group = null;
        if (data is null)
        {
            return null;
        }

        TlsDecodeResult<ushort> decoded = KeyShareExtension.DecodeSelectedGroup(data);
        if (!decoded.Succeeded)
        {
            return decoded.Alert;
        }

        group = decoded.Value;
        bool offeredWithoutShare = settings.SupportedGroups.Contains(decoded.Value) && settings.CanShare(decoded.Value) && shares.TrueForAll(share => share.Group != decoded.Value);
        return offeredWithoutShare ? null : TlsAlertDescription.IllegalParameter;
    }

    private void Retry(ushort cipherSuite, byte[] encoded, ushort? group, byte[]? cookie, Tls13HandshakeOutputBuilder output)
    {
        retried = true;
        CipherSuite = Tls13CipherSuite.Find(cipherSuite);
        StartTranscript();
        Transcript.ReplaceWithMessageHash();
        Transcript.Append(encoded);
        if (group is { } retryGroup)
        {
            DisposeShares();
            shares = [random.CreateKeyShare(retryGroup)];
        }

        // RFC 8446 sections 4.1.2 and 4.2.10: the second hello never offers early data, and
        // keeps the ticket only when the suite the server chose shares its hash.
        pskOffer = pskOffer is not null && CipherSuite!.KeySchedule.HashAlgorithm == SessionSchedule.HashAlgorithm
            ? pskOffer with { EarlyData = false }
            : null;
        SendClientHello(cookie, output);
    }

    private TlsAlertDescription? ReceiveKeyShare(ServerHello hello, byte[] encoded, Tls13HandshakeOutputBuilder output)
    {
        TlsAlertDescription? alert = CheckExtensionTypes(hello.Extensions, pskOffer is null ? ServerHelloExtensions : ResumedServerHelloExtensions)
            ?? ReceiveEchConfirmation(hello, encoded)
            ?? ReadSelectedIdentity(FindExtension(hello.Extensions, TlsExtensionType.PreSharedKey), hello.CipherSuite);
        return alert ?? ReceiveServerShare(hello, encoded, output);
    }

    /// <summary>A HelloRetryRequest may carry <c>encrypted_client_hello</c> only when the hello did (RFC 9849 section 7.2.1).</summary>
    private TlsExtensionType[] AllowedRetryRequestExtensions() =>
        WasOffered(TlsExtensionType.EncryptedClientHello) ? RetryRequestExtensionsWithEch : RetryRequestExtensions;

    /// <summary>
    /// With an ECH offer, reads the server's confirmation in its HelloRetryRequest or
    /// ServerHello and moves the transcript to the hello the server answered (RFC 9849
    /// section 7.2); a GREASE extension's answer is ignored (section 6.2.1).
    /// </summary>
    private TlsAlertDescription? ReceiveEchConfirmation(ServerHello hello, byte[] encoded)
    {
        if (ech is null)
        {
            return null;
        }

        Tls13KeySchedule schedule = Tls13CipherSuite.Find(hello.CipherSuite)!.KeySchedule;
        TlsAlertDescription? alert = hello.IsHelloRetryRequest ? ech.ReceiveHelloRetryRequest(hello, schedule) : ech.ReceiveServerHello(encoded, schedule, transcript);
        UseTranscriptHello(ech.TranscriptHello);
        return alert;
    }

    /// <summary>Computes the shared secret from the ServerHello's <c>key_share</c> and the client's share of its group, and enters the handshake keys.</summary>
    private TlsAlertDescription? ReceiveServerShare(ServerHello hello, byte[] encoded, Tls13HandshakeOutputBuilder output)
    {
        byte[]? data = FindExtension(hello.Extensions, TlsExtensionType.KeyShare);
        if (data is null)
        {
            return TlsAlertDescription.MissingExtension;
        }

        TlsDecodeResult<KeyShareEntry> serverShare = KeyShareExtension.DecodeServerShare(data);
        if (!serverShare.Succeeded)
        {
            return serverShare.Alert;
        }

        Tls13KeyShare? share = shares.Find(candidate => candidate.Group == serverShare.Value.Group);
        byte[]? sharedSecret = share?.ComputeSharedSecret(serverShare.Value.KeyExchange);
        if (sharedSecret is null)
        {
            return TlsAlertDescription.IllegalParameter;
        }

        EnterHandshakeKeys(hello.CipherSuite, encoded, serverShare.Value.Group, sharedSecret, output);
        return null;
    }

    /// <summary>
    /// RFC 8446 section 4.2.11: a ServerHello's <c>pre_shared_key</c> selects the one identity
    /// offered, index 0, with a suite of the ticket's hash; anything else is <c>illegal_parameter</c>.
    /// After an ECH rejection the server answered the outer hello, whose <c>pre_shared_key</c>
    /// is GREASE, so selecting any identity is <c>illegal_parameter</c> (RFC 9849 section 6.1.2).
    /// </summary>
    private TlsAlertDescription? ReadSelectedIdentity(byte[]? data, ushort cipherSuite)
    {
        if (data is null)
        {
            return null;
        }

        if (ech is { Rejected: true })
        {
            return TlsAlertDescription.IllegalParameter;
        }

        TlsDecodeResult<ushort> selected = PreSharedKeyExtension.DecodeSelected(data);
        if (!selected.Succeeded)
        {
            return selected.Alert;
        }

        IsResumed = SelectsTheOfferedTicket(selected.Value, cipherSuite);
        return IsResumed ? null : TlsAlertDescription.IllegalParameter;
    }

    /// <summary>Returns whether <paramref name="selectedIdentity" /> is the one identity offered, index 0, and <paramref name="cipherSuite" /> hashes as the ticket's suite does.</summary>
    private bool SelectsTheOfferedTicket(ushort selectedIdentity, ushort cipherSuite) =>
        selectedIdentity == 0 && Tls13CipherSuite.Find(cipherSuite)!.KeySchedule.HashAlgorithm == SessionSchedule.HashAlgorithm;

    private void EnterHandshakeKeys(ushort cipherSuite, byte[] encoded, ushort group, byte[] sharedSecret, Tls13HandshakeOutputBuilder output)
    {
        CipherSuite ??= Tls13CipherSuite.Find(cipherSuite);
        if (transcript is null)
        {
            StartTranscript();
        }

        Transcript.Append(encoded);
        NegotiatedGroup = group;
        DisposeShares();
        byte[] earlySecret = IsResumed ? sessionEarlySecret : Schedule.ComputeEarlySecret(null);
        byte[] handshakeSecret = Schedule.ComputeHandshakeSecret(earlySecret, sharedSecret);
        byte[] serverHelloHash = Transcript.GetCurrentHash();
        clientHandshakeTrafficSecret = Schedule.DeriveClientHandshakeTrafficSecret(handshakeSecret, serverHelloHash);
        serverHandshakeTrafficSecret = Schedule.DeriveServerHandshakeTrafficSecret(handshakeSecret, serverHelloHash);
        masterSecret = Schedule.ComputeMasterSecret(handshakeSecret);
        LogSecret("CLIENT_HANDSHAKE_TRAFFIC_SECRET", clientHandshakeTrafficSecret);
        LogSecret("SERVER_HANDSHAKE_TRAFFIC_SECRET", serverHandshakeTrafficSecret);
        output.Install(TlsEncryptionLevel.Handshake, TlsTrafficDirection.Read, serverHandshakeTrafficSecret);
        output.Install(TlsEncryptionLevel.Handshake, TlsTrafficDirection.Write, clientHandshakeTrafficSecret);
        state = State.WaitEncryptedExtensions;
    }

    private TlsAlertDescription? ReceiveEncryptedExtensions(byte[] body, byte[] encoded)
    {
        TlsDecodeResult<EncryptedExtensions> decoded = EncryptedExtensions.Decode(body);
        if (!decoded.Succeeded)
        {
            return decoded.Alert;
        }

        IReadOnlyList<TlsExtension> extensions = [.. decoded.Value.Extensions.Where(extension => !IsPassedOver(extension.Type))];
        TlsAlertDescription? alert = ReadEncryptedExtensions(extensions);
        if (alert is not null)
        {
            return alert;
        }

        ServerQuicTransportParameters = FindExtension(extensions, TlsExtensionType.QuicTransportParameters);
        Transcript.Append(encoded);

        // RFC 8446 section 2.2: a resumed handshake authenticates with the PSK, so the server's Finished comes next.
        state = IsResumed ? State.WaitFinished : State.WaitCertificateOrRequest;
        return null;
    }

    /// <summary>Checks each EncryptedExtensions extension may be there, then reads the ALPN protocol and the early data indication.</summary>
    private TlsAlertDescription? ReadEncryptedExtensions(IReadOnlyList<TlsExtension> extensions) =>
        extensions.Select(extension => CheckEncryptedExtensionType(extension.Type)).FirstOrDefault(found => found is not null)
            ?? ReadApplicationProtocol(FindExtension(extensions, TlsExtensionType.ApplicationLayerProtocolNegotiation))
            ?? ReadEarlyDataIndication(FindExtension(extensions, TlsExtensionType.EarlyData))
            ?? ReadEchRetryConfigs(FindExtension(extensions, TlsExtensionType.EncryptedClientHello));

    /// <summary>
    /// RFC 9849 sections 6.1.4 and 6.2.1: a server that accepted ECH sends no
    /// <c>encrypted_client_hello</c> here (<c>unsupported_extension</c>); one that rejected it,
    /// or answered GREASE, may send <c>retry_configs</c>, which must decode, and both are kept.
    /// </summary>
    private TlsAlertDescription? ReadEchRetryConfigs(byte[]? data)
    {
        if (data is null)
        {
            return null;
        }

        if (EncryptedClientHelloAccepted)
        {
            return TlsAlertDescription.UnsupportedExtension;
        }

        TlsDecodeResult<EchConfigList> configs = EncryptedClientHelloExtension.DecodeRetryConfigs(data);
        if (!configs.Succeeded)
        {
            return configs.Alert;
        }

        EncryptedClientHelloRetryConfigs = configs.Value;
        return null;
    }

    /// <summary>
    /// RFC 8446 section 4.2.10: an empty <c>early_data</c> accepts the early data, and only
    /// for the ticket offered, resumed with its own suite and ALPN protocol; otherwise it is
    /// <c>illegal_parameter</c>. Without one the server rejected (and skipped) it.
    /// </summary>
    private TlsAlertDescription? ReadEarlyDataIndication(byte[]? data)
    {
        if (data is null)
        {
            return null;
        }

        bool acceptable = IsResumed
            && CipherSuite!.Code == offeredSession!.CipherSuite
            && ApplicationProtocol == offeredSession.ApplicationProtocol;
        TlsAlertDescription? alert = EarlyDataExtension.DecodeIndication(data) ?? (acceptable ? null : TlsAlertDescription.IllegalParameter);
        EarlyDataAccepted = alert is null;
        return alert;
    }

    private TlsAlertDescription? CheckEncryptedExtensionType(TlsExtensionType type)
    {
        if (ForbiddenInEncryptedExtensions.Contains(type))
        {
            return RefuseMisplacedExtension();
        }

        return type == TlsExtensionType.SupportedGroups || WasOffered(type) ? null : TlsAlertDescription.UnsupportedExtension;
    }

    private bool WasOffered(TlsExtensionType type) => transcriptHello!.Extensions.Any(extension => extension.Type == type);

    private bool IsPassedOver(TlsExtensionType type) =>
        settings.RecognisedExtensions is { } recognised && !recognised.Contains(type) && !WasOffered(type);

    // RFC 8446 section 4.2: an extension the client knows, in a message it is not specified for.
    private TlsAlertDescription RefuseMisplacedExtension()
    {
        extensionMisplaced = true;
        return TlsAlertDescription.IllegalParameter;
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

    private TlsAlertDescription? ReceiveCertificateRequest(byte[] body, byte[] encoded, Tls13HandshakeOutputBuilder output)
    {
        // Only a client that passes uninvited requests over lets one this far: it is neither read nor answered.
        if (state == State.Connected && !WasOffered(TlsExtensionType.PostHandshakeAuth))
        {
            return null;
        }

        TlsDecodeResult<CertificateRequest> decoded = CertificateRequest.Decode(body);
        if (!decoded.Succeeded)
        {
            return Refuse(decoded);
        }

        TlsAlertDescription? rejection = AcceptCertificateRequestFields(decoded.Value);
        if (rejection is not null)
        {
            return rejection;
        }

        if (state == State.Connected)
        {
            PostHandshakeCertificateRequestCount++;
            return AnswerPostHandshakeRequest(certificateRequestContext, requestedSchemes!, encoded, output);
        }

        Transcript.Append(encoded);
        state = State.WaitCertificate;
        return null;
    }

    // Checks a CertificateRequest's context and extensions and remembers the context and the signature schemes and
    // authorities it asks for; the alert to send when it is malformed, else null. After the handshake an empty context
    // is taken as well, as OpenSSL and Schannel do (ADR-1990).
    private TlsAlertDescription? AcceptCertificateRequestFields(CertificateRequest request)
    {
        if (request.CertificateRequestContext.Length != 0 && state != State.Connected && !settings.AcceptsCertificateRequestContextInHandshake)
        {
            return TlsAlertDescription.IllegalParameter;
        }

        TlsDecodeResult<IReadOnlyList<ushort>> schemes = SignatureAlgorithmsExtension.Decode(FindExtension(request.Extensions, TlsExtensionType.SignatureAlgorithms)!);
        if (!schemes.Succeeded)
        {
            return schemes.Alert;
        }

        TlsDecodeResult<IReadOnlyList<byte[]>> authorities = ReadRequestedAuthorities(request.Extensions);
        if (!authorities.Succeeded)
        {
            return authorities.Alert;
        }

        requestedSchemes = schemes.Value;
        requestedAuthorities = authorities.Value;
        certificateRequestContext = request.CertificateRequestContext;
        return null;
    }

    /// <summary>
    /// RFC 8446 section 4.2.4: the DER distinguished names of the authorities a CertificateRequest's
    /// <c>certificate_authorities</c> names; none when it carries no such extension.
    /// </summary>
    private static TlsDecodeResult<IReadOnlyList<byte[]>> ReadRequestedAuthorities(IReadOnlyList<TlsExtension> extensions) =>
        FindExtension(extensions, TlsExtensionType.CertificateAuthorities) is { } data
            ? CertificateAuthoritiesExtension.Decode(data)
            : TlsDecodeResult<IReadOnlyList<byte[]>>.Success([]);

    /// <summary>
    /// Answers a post-handshake CertificateRequest (RFC 8446 section 4.6.2) at the
    /// Application level: Certificate echoing its context, CertificateVerify when a
    /// certificate fits, and Finished keyed from the client application traffic secret in
    /// force, over the handshake's transcript plus this request and answer (section 4.4).
    /// The handshake's own transcript is left as it was for the next request.
    /// </summary>
    private TlsAlertDescription? AnswerPostHandshakeRequest(byte[] context, IReadOnlyList<ushort> schemes, byte[] encoded, Tls13HandshakeOutputBuilder output)
    {
        using TranscriptHash requestTranscript = Transcript.Clone();
        requestTranscript.Append(encoded);
        if (!TrySendClientCertificate(context, schemes, requestTranscript, TlsEncryptionLevel.Application, output))
        {
            return TlsAlertDescription.InternalError;
        }

        Finished finished = new(Schedule.ComputeFinishedVerifyData(clientApplicationTrafficSecret, requestTranscript.GetCurrentHash()));
        SendHandshakeMessage(finished.Encode(), requestTranscript, TlsEncryptionLevel.Application, output);
        return null;
    }

    /// <summary>
    /// RFC 8879 section 4: an algorithm not offered, a wrong <c>uncompressed_length</c> or
    /// data that does not decompress is <c>bad_certificate</c>; the decompressed body is then
    /// read as the Certificate, and the CompressedCertificate as sent enters the transcript.
    /// </summary>
    private TlsAlertDescription? ReceiveCompressedCertificate(byte[] body, byte[] encoded)
    {
        TlsDecodeResult<CompressedCertificate> decoded = CompressedCertificate.Decode(body);
        if (!decoded.Succeeded)
        {
            return decoded.Alert;
        }

        // OpenSSL holds the Certificate inside to the limit of one sent uncompressed, before it decompresses (ADR-1898).
        if (decoded.Value.UncompressedLength > HandshakeMessageLimits.LongestCertificateBody)
        {
            messageRefusedByHeader = true;
            return TlsAlertDescription.IllegalParameter;
        }

        byte[]? certificateBody = decoded.Value.Decompress(settings.CertificateCompressionAlgorithms);
        return certificateBody is null ? TlsAlertDescription.BadCertificate : ReceiveCertificate(certificateBody, encoded);
    }

    private TlsAlertDescription? ReceiveCertificate(byte[] body, byte[] encoded)
    {
        TlsDecodeResult<CertificateMessage> decoded = CertificateMessage.Decode(body);
        if (!decoded.Succeeded)
        {
            return decoded.Alert;
        }

        CertificateMessage message = decoded.Value;
        TlsAlertDescription? alert = CheckCertificateShape(message);
        if (alert is not null)
        {
            return alert;
        }

        alert = ReadCertificateEntryExtensions(message.CertificateList, out byte[]? ocspResponse);
        if (alert is not null)
        {
            return alert;
        }

        ServerCertificates = [.. message.CertificateList.Select(entry => entry.CertificateData)];
        alert = VerifyServerCertificates(ocspResponse);
        if (alert is not null)
        {
            return alert;
        }

        Transcript.Append(encoded);
        state = State.WaitCertificateVerify;
        return null;
    }

    /// <summary>Hands the chain to the verifier, then with <c>--cert-status</c> checks the response stapled to the leaf.</summary>
    private TlsAlertDescription? VerifyServerCertificates(byte[]? ocspResponse)
    {
        OcspResponse = ocspResponse;

        // RFC 9849 section 6.1.6: after a rejection the server is authenticated as the public name.
        string? name = ech is { Rejected: true } ? ech.Config.PublicName : settings.ServerName;
        ServerCertificateVerdict verdict = verifier.Verify(new ServerCertificateChain(ServerCertificates, name, ocspResponse)
        {
            ProtocolVersion = Tls13ClientHelloBuilder.Tls13Version,
            CipherSuite = CipherSuite!.Code,
            ApplicationProtocol = ApplicationProtocol,
        });
        if (!verdict.IsAccepted)
        {
            certificateRejection = verdict.Rejection;
            return verdict.Alert;
        }

        return CheckCertificateStatus(ocspResponse);
    }

    private TlsAlertDescription? CheckCertificateStatus(byte[]? ocspResponse)
    {
        if (!settings.RequestOcspStatus)
        {
            return null;
        }

        CertificateStatus = OcspStapleVerifier.Verify(ocspResponse, ServerCertificates, settings.TimeProvider.GetUtcNow());
        if (CertificateStatus.IsGood || settings.DefersCertificateStatusRejection)
        {
            return null;
        }

        certificateStatusRejection = CertificateStatus;
        return TlsAlertDescription.BadCertificateStatusResponse;
    }

    private TlsAlertDescription? CheckCertificateShape(CertificateMessage message)
    {
        if (message.CertificateRequestContext.Length != 0)
        {
            return TlsAlertDescription.IllegalParameter;
        }

        if (message.CertificateList.Count == 0)
        {
            // RFC 8446 section 4.4.2.4: an empty server Certificate is a decode_error.
            return TlsAlertDescription.DecodeError;
        }

        if (message.CertificateList.Any(entry => CertificateDer.HasBytesAfterIt(entry.CertificateData)))
        {
            certificateLengthMismatched = true;
            return TlsAlertDescription.DecodeError;
        }

        serverKey = TlsCertificatePublicKey.Read(message.CertificateList[0].CertificateData);
        return serverKey is null ? TlsAlertDescription.BadCertificate : null;
    }

    private TlsAlertDescription? ReadCertificateEntryExtensions(IReadOnlyList<CertificateEntry> entries, out byte[]? ocspResponse)
    {
        ocspResponse = null;
        TlsAlertDescription? refusal = entries.SelectMany(entry => entry.Extensions)
            .Select(extension => CheckCertificateEntryExtension(extension)).FirstOrDefault(found => found is not null);
        if (refusal is not null)
        {
            return refusal;
        }

        byte[]? data = WasOffered(TlsExtensionType.StatusRequest) ? FindExtension(entries[0].Extensions, TlsExtensionType.StatusRequest) : null;
        return data is null ? null : ReadStapledResponse(data, out ocspResponse);
    }

    // Of what this client offers, only status_request is specified for a Certificate (RFC 8446 section 4.2).
    private TlsAlertDescription? CheckCertificateEntryExtension(TlsExtension extension)
    {
        if (extension.Type == TlsExtensionType.StatusRequest)
        {
            return CheckStatusRequest(extension.Data);
        }

        return IsPassedOver(extension.Type) ? null : RefuseCertificateEntryExtension(extension.Type);
    }

    private TlsAlertDescription? CheckStatusRequest(byte[] data)
    {
        if (settings.IgnoresUnrequestedOcspResponse)
        {
            return RefuseStaple(StatusRequestExtension.DecodeOcspResponse(data), data);
        }

        return WasOffered(TlsExtensionType.StatusRequest) ? null : TlsAlertDescription.UnsupportedExtension;
    }

    // OpenSSL answers a staple of another status type with decode_error. LibreSSL, which the Schannel build's curl uses for QUIC, sends illegal_parameter.
    private TlsAlertDescription? RefuseStaple(TlsDecodeResult<byte[]> decoded, byte[] data) =>
        !settings.RefusesUndecodableOcspResponse && data.Length > 0 && decoded.ReadFault == TlsReadFault.UnsupportedStatusType
            ? TlsAlertDescription.IllegalParameter
            : Refuse(decoded);

    private TlsAlertDescription RefuseCertificateEntryExtension(TlsExtensionType type) =>
        settings.RecognisedExtensions is not null || WasOffered(type) ? RefuseMisplacedExtension() : TlsAlertDescription.UnsupportedExtension;

    private TlsAlertDescription? ReadStapledResponse(byte[] data, out byte[]? ocspResponse)
    {
        TlsDecodeResult<byte[]> decoded = StatusRequestExtension.DecodeOcspResponse(data);
        ocspResponse = decoded.Succeeded ? decoded.Value : null;
        if (ocspResponse is null || !settings.RefusesUndecodableOcspResponse || OcspBasicResponse.IsOcspResponse(ocspResponse))
        {
            return RefuseStaple(decoded, data);
        }

        undecodableOcspResponse = ocspResponse;
        return TlsAlertDescription.BadCertificateStatusResponse;
    }

    private TlsAlertDescription? JudgeSignatureScheme(byte[] certificateVerify)
    {
        if (certificateVerify.Length < sizeof(ushort))
        {
            readFault = TlsReadFault.BadPacket;
            return TlsAlertDescription.DecodeError;
        }

        if (settings.SignatureAlgorithms.Contains(BinaryPrimitives.ReadUInt16BigEndian(certificateVerify)))
        {
            return null;
        }

        readFault = TlsReadFault.WrongSignatureType;
        return TlsAlertDescription.IllegalParameter;
    }

    private TlsAlertDescription? ReceiveCertificateVerify(byte[] body, byte[] encoded)
    {
        // The scheme is judged before the signature that follows it is read, as OpenSSL does.
        if (JudgeSignatureScheme(body) is { } refused)
        {
            return refused;
        }

        TlsDecodeResult<CertificateVerify> decoded = CertificateVerify.Decode(body);
        if (!decoded.Succeeded)
        {
            return Refuse(decoded);
        }

        byte[] content = TlsSignatureScheme.BuildCertificateVerifyContent(true, Transcript.GetCurrentHash());
        TlsSignatureRule? rule = TlsSignatureScheme.FindRule(decoded.Value.Algorithm);
        TlsAlertDescription? alert = serverKey!.VerifySignature(rule, content, decoded.Value.Signature);
        if (alert is not null)
        {
            refusedSignature = TlsRefusedSignature.Behind(alert, serverKey, rule, decoded.Value.Signature);
            readFault = alert == TlsAlertDescription.IllegalParameter ? TlsReadFault.WrongSignatureType : null;
            return alert;
        }

        PeerSignatureScheme = decoded.Value.Algorithm;
        PeerSignatureKeyAlgorithmOid = serverKey.AlgorithmOid;
        Transcript.Append(encoded);
        state = State.WaitFinished;
        return null;
    }

    private TlsAlertDescription? ReceiveFinished(byte[] body, byte[] encoded, Tls13HandshakeOutputBuilder output)
    {
        byte[] expected = Schedule.ComputeFinishedVerifyData(serverHandshakeTrafficSecret, Transcript.GetCurrentHash());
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

        Transcript.Append(encoded);
        if (ech is { Rejected: true })
        {
            // RFC 9849 section 6.1.6: the outer handshake is authenticated; end it before any application data.
            return TlsAlertDescription.EchRequired;
        }

        byte[] serverFinishedHash = Transcript.GetCurrentHash();
        byte[] serverApplicationTrafficSecret = Schedule.DeriveServerApplicationTrafficSecret(masterSecret, serverFinishedHash);
        output.Install(TlsEncryptionLevel.Application, TlsTrafficDirection.Read, serverApplicationTrafficSecret);
        clientApplicationTrafficSecret = Schedule.DeriveClientApplicationTrafficSecret(masterSecret, serverFinishedHash);
        ExporterMasterSecret = Schedule.DeriveExporterMasterSecret(masterSecret, serverFinishedHash);
        LogSecret("CLIENT_TRAFFIC_SECRET_0", clientApplicationTrafficSecret);
        LogSecret("SERVER_TRAFFIC_SECRET_0", serverApplicationTrafficSecret);
        LogSecret("EXPORTER_SECRET", ExporterMasterSecret);
        return SendClientFinishedFlight(output);
    }

    /// <summary>Sends the client's last flight: EndOfEarlyData when accepted early data ends, the requested certificate, and Finished; then the connection is up. Returns the alert that ends the handshake instead when the requested certificate cannot be sent or signed.</summary>
    private TlsAlertDescription? SendClientFinishedFlight(Tls13HandshakeOutputBuilder output)
    {
        if (EarlyDataAccepted && settings.SendEndOfEarlyData)
        {
            // RFC 8446 section 4.5: accepted early data ends, under the early keys, before the client's flight.
            SendHandshakeMessage(new HandshakeMessage(HandshakeType.EndOfEarlyData, []).Encode(), Transcript, TlsEncryptionLevel.EarlyData, output);
        }

        if (requestedSchemes is not null && !TrySendClientCertificate(certificateRequestContext, requestedSchemes, Transcript, TlsEncryptionLevel.Handshake, output))
        {
            return TlsAlertDescription.InternalError;
        }

        Finished finished = new(Schedule.ComputeFinishedVerifyData(clientHandshakeTrafficSecret, Transcript.GetCurrentHash()));
        SendHandshakeMessage(finished.Encode(), output);
        output.Install(TlsEncryptionLevel.Application, TlsTrafficDirection.Write, clientApplicationTrafficSecret);
        ResumptionMasterSecret = Schedule.DeriveResumptionMasterSecret(masterSecret, Transcript.GetCurrentHash());
        state = State.Connected;
        return null;
    }

    /// <summary>
    /// Sends the certificate that fits the request, or an empty one; false when that certificate's chain is refused, with nothing sent,
    /// or its key asks for a longer salt than TLS's, with its Certificate sent.
    /// </summary>
    private bool TrySendClientCertificate(
        byte[] context,
        IReadOnlyList<ushort> schemes,
        TranscriptHash to,
        TlsEncryptionLevel level,
        Tls13HandshakeOutputBuilder output)
    {
        TlsClientCertificate? certificate = settings.ClientCertificateChooser is { } choose
            ? choose(requestedAuthorities)
            : settings.ClientCertificate;
        ushort scheme = certificate is null ? (ushort)0 : schemes.FirstOrDefault(certificate.SigningKey.CanSign);
        if (scheme == 0)
        {
            // RFC 8446 section 4.4.2: no suitable certificate is an empty Certificate and no CertificateVerify.
            SendHandshakeMessage(new CertificateMessage(context, []).Encode(), to, level, output);
            return true;
        }

        if (certificate!.IsChainRefused)
        {
            clientCertificateChainRefused = true;
            return false;
        }

        CertificateEntry[] entries = [.. certificate.CertificateChain.Select(der => new CertificateEntry(der, []))];
        SendHandshakeMessage(new CertificateMessage(context, entries).Encode(), to, level, output);
        ClientCertificateSent = true;
        return TrySendCertificateVerify(certificate.SigningKey, scheme, to, level, output);
    }

    /// <summary>Signs the transcript with the client's key; false, with nothing sent, when the key asks for a longer salt than TLS's.</summary>
    private bool TrySendCertificateVerify(TlsSigningKey key, ushort scheme, TranscriptHash to, TlsEncryptionLevel level, Tls13HandshakeOutputBuilder output)
    {
        if (key.RequiresLongerSaltThan(TlsSignatureScheme.FindRule(scheme)!))
        {
            clientKeyRequiresLongerSalt = true;
            return false;
        }

        byte[] content = TlsSignatureScheme.BuildCertificateVerifyContent(false, to.GetCurrentHash());
        SendHandshakeMessage(new CertificateVerify(scheme, key.Sign(scheme, content)).Encode(), to, level, output);
        return true;
    }

    private TlsAlertDescription? ReceiveNewSessionTicket(byte[] body)
    {
        TlsDecodeResult<NewSessionTicket> decoded = NewSessionTicket.Decode(body);
        if (!decoded.Succeeded)
        {
            return Refuse(decoded);
        }

        byte[]? earlyData = FindExtension(decoded.Value.Extensions, TlsExtensionType.EarlyData);
        TlsDecodeResult<uint> maxEarlyDataSize = earlyData is null ? TlsDecodeResult<uint>.Success(0) : EarlyDataExtension.DecodeMaxEarlyDataSize(earlyData);
        if (!maxEarlyDataSize.Succeeded)
        {
            return maxEarlyDataSize.Alert;
        }

        KeepTicket(decoded.Value, RecordSession(decoded.Value, maxEarlyDataSize.Value));
        return null;
    }

    private void KeepTicket(NewSessionTicket ticket, TlsSessionRecord session)
    {
        if (tickets.Count == MaximumTicketsKept)
        {
            tickets.RemoveAt(0);
            sessions.RemoveAt(0);
        }

        tickets.Add(ticket);
        sessions.Add(session);
        ReceivedTicketCount++;
        SessionReceived?.Invoke(session);
    }

    /// <summary>The session a NewSessionTicket stands for: its PSK is HKDF-Expand-Label(resumption_master_secret, "resumption", ticket_nonce) (RFC 8446 section 4.6.1).</summary>
    private TlsSessionRecord RecordSession(NewSessionTicket ticket, uint maxEarlyDataSize) =>
        new(
            Tls13ClientHelloBuilder.Tls13Version,
            CipherSuite!.Code,
            SHA256.HashData(ticket.Ticket),
            Schedule.DeriveResumptionPreSharedKey(ResumptionMasterSecret!, ticket.TicketNonce),
            ticket.Ticket,
            ticket.TicketLifetime,
            ticket.TicketAgeAdd,
            maxEarlyDataSize,
            settings.TimeProvider.GetUtcNow())
        {
            ServerName = settings.ServerName,
            ApplicationProtocol = ApplicationProtocol,
            Group = NegotiatedGroup!.Value,
            PeerCertificate = IsResumed ? offeredSession!.PeerCertificate : ServerCertificates[0],
        };

    /// <summary>
    /// Chooses to offer <see cref="Tls13ClientSettings.ResumptionSession" /> when it can be
    /// resumed at <paramref name="now" /> with an offered suite's hash for the same host, and
    /// early data with it when asked for and the ticket, its suite (which the server must
    /// choose) and its ALPN protocol allow it (RFC 8446 section 4.2.10).
    /// </summary>
    private void OfferSession(DateTimeOffset now)
    {
        TlsSessionRecord? session = settings.ResumptionSession;
        if (session is null || !CanOffer(session, now))
        {
            return;
        }

        offeredSession = session;
        sessionEarlySecret = SessionSchedule.ComputeEarlySecret(session.PreSharedKey);
        EarlyDataOffered = CanSendEarlyData(session);
        PskIdentity identity = new(session.Ticket, session.ObfuscatedTicketAgeAt(now));
        pskOffer = new Tls13PskOffer(identity, SessionSchedule.HashLength, EarlyDataOffered);
    }

    private bool CanOffer(TlsSessionRecord session, DateTimeOffset now) =>
        Tls13CipherSuite.Find(session.CipherSuite) is { } sessionSuite
            && session.CanResumeAt(now)
            && string.Equals(session.ServerName, settings.ServerName, StringComparison.OrdinalIgnoreCase)
            && settings.CipherSuites.Any(code => Tls13CipherSuite.Find(code)!.KeySchedule.HashAlgorithm == sessionSuite.KeySchedule.HashAlgorithm);

    /// <summary>Early data goes with the ticket when asked for, when the ticket allows some, and when the settings offer its suite and ALPN protocol.</summary>
    private bool CanSendEarlyData(TlsSessionRecord session) =>
        settings.OfferEarlyData
            && session.MaxEarlyDataSize > 0
            && settings.CipherSuites.Contains(session.CipherSuite)
            && (session.ApplicationProtocol is null || settings.ApplicationProtocols.Contains(session.ApplicationProtocol));

    /// <summary>
    /// Replaces the zero binder the builder left with the real one (RFC 8446 section
    /// 4.2.11.2): the Finished HMAC under the resumption binder key over the transcript so far
    /// and the hello up to its binders list.
    /// </summary>
    private ClientHello BindPsk(ClientHello hello)
    {
        byte[] encoded = hello.Encode();
        ReadOnlySpan<byte> truncated = encoded.AsSpan(0, encoded.Length - (3 + pskOffer!.BinderLength));
        using TranscriptHash prefix = transcript?.Clone() ?? SessionSchedule.CreateTranscriptHash();
        prefix.Append(truncated);
        byte[] binderKey = SessionSchedule.DeriveResumptionBinderKey(sessionEarlySecret);
        byte[] binder = SessionSchedule.ComputePskBinder(binderKey, prefix.GetCurrentHash());
        TlsExtension offered = PreSharedKeyExtension.EncodeOffered(new OfferedPsks([pskOffer.Identity], [binder]));
        return hello with { Extensions = [.. hello.Extensions.SkipLast(1), offered] };
    }

    /// <summary>
    /// With a supported config in <see cref="Tls13ClientSettings.EncryptedClientHelloConfigs" />
    /// sets up the offer to it; otherwise, with <see cref="Tls13ClientSettings.SendEncryptedClientHelloGrease" />,
    /// builds the GREASE extension every ClientHello of this handshake carries (RFC 9849 section 6.2.1).
    /// </summary>
    private void PrepareEncryptedClientHello(byte[] clientRandom, byte[] legacySessionId)
    {
        if (settings.EncryptedClientHelloConfigs?.SupportedConfig is { } config)
        {
            ech = EchClientHello.Create(settings, config, random, clientRandom, legacySessionId);
        }
        else if (settings.SendEncryptedClientHelloGrease)
        {
            echGrease = EchClientHello.CreateGrease(settings, random, [.. shares.Select(share => share.Entry)], clientRandom, legacySessionId);
        }
    }

    /// <summary>Sends the next ClientHello: with an ECH offer the outer hello, whose inner hello the transcript holds until the server rejects it.</summary>
    private void SendClientHello(byte[]? cookie, Tls13HandshakeOutputBuilder output)
    {
        clientHello = BuildClientHello(cookie);
        UseTranscriptHello(ech?.TranscriptHello ?? clientHello);
        transcript?.Append(clientHelloBytes);
        output.Send(TlsEncryptionLevel.Initial, clientHello.Encode());
    }

    /// <summary>
    /// Builds the ClientHello to send: the ECH outer hello, whose inner hello carries the
    /// bound ticket, or the plain one with its PSK binders filled in when a session is offered.
    /// </summary>
    private ClientHello BuildClientHello(byte[]? cookie)
    {
        KeyShareEntry[] entries = [.. shares.Select(share => share.Entry)];
        return ech?.Build(entries, cookie, pskOffer, BindOfferedPsk) ?? BindOfferedPsk(helloBuilder!.Build(entries, cookie, pskOffer, echGrease));
    }

    private ClientHello BindOfferedPsk(ClientHello hello) => pskOffer is null ? hello : BindPsk(hello);

    /// <summary>Hands one secret to <see cref="Tls13ClientSettings.KeyLog" /> with the random of the hello the transcript holds.</summary>
    private void LogSecret(string label, byte[] secret) => settings.KeyLog?.Append(label, transcriptHello!.Random, secret);

    private void UseTranscriptHello(ClientHello hello)
    {
        transcriptHello = hello;
        clientHelloBytes = hello.Encode();
    }

    private void SendHandshakeMessage(byte[] message, Tls13HandshakeOutputBuilder output) =>
        SendHandshakeMessage(message, Transcript, TlsEncryptionLevel.Handshake, output);

    private static void SendHandshakeMessage(byte[] message, TranscriptHash to, TlsEncryptionLevel level, Tls13HandshakeOutputBuilder output)
    {
        to.Append(message);
        output.Send(level, message);
    }

    private void StartTranscript()
    {
        transcript = Schedule.CreateTranscriptHash();
        transcript.Append(clientHelloBytes);
    }

    private void DisposeShares()
    {
        foreach (Tls13KeyShare share in shares)
        {
            share.Dispose();
        }

        shares = [];
    }

    // OpenSSL calls fields that do not add up to the message a length mismatch, unless it names something closer.
    private TlsAlertDescription? Refuse<T>(TlsDecodeResult<T> decoded)
    {
        readFault = decoded.ReadFault ?? (decoded.Alert == TlsAlertDescription.DecodeError ? TlsReadFault.LengthMismatch : null);
        return decoded.Alert;
    }

    private void Fail(TlsAlertDescription alert)
    {
        state = State.Failed;
        Failure = new TlsHandshakeFailure(alert, certificateRejection) { CertificateStatusRejection = certificateStatusRejection, EchRetryConfigs = EncryptedClientHelloRetryConfigs, ClientCertificateChainRefused = clientCertificateChainRefused, ClientKeyRequiresLongerSalt = clientKeyRequiresLongerSalt, UndecodableOcspResponse = undecodableOcspResponse, ExtensionMisplaced = extensionMisplaced, MessageRefusedByHeader = messageRefusedByHeader, CertificateLengthMismatched = certificateLengthMismatched, ReadFault = readFault, RefusedSignature = refusedSignature };
    }
}
