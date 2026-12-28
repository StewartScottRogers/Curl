using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Curl.Tls;

/// <summary>
/// Runs a client handshake that offers TLS 1.3 and TLS 1.2 (and below) in one ClientHello
/// over a caller's byte stream, and continues on the version the ServerHello picks
/// (ADR-0140, "Class structure"). The hello is the TLS 1.3 one with the TLS 1.2 offer added
/// (<see cref="TlsClientSettings" />). The server's first plaintext handshake records are
/// read until its first message is whole: a ServerHello without <c>supported_versions</c>
/// hands the sent hello to <see cref="Tls12ClientHandshake" />, which refuses either RFC
/// 8446 section 4.1.3 downgrade sentinel; anything else, a HelloRetryRequest, an alert or a
/// malformed record included, goes to <see cref="Tls13ClientHandshake" />, which judges it
/// as it would after a TLS 1.3-only hello. Either way the chosen record layer reads the
/// server's records from the first byte.
/// </summary>
public static class TlsClientConnection
{
    /// <summary>
    /// Runs the handshake over <paramref name="transport" />. On success the returned
    /// stream owns the transport; on failure the alert has been sent (unless the server
    /// sent one or closed the transport) and the transport is left to the caller. Only
    /// cancellation and the transport's own failures are thrown.
    /// </summary>
    /// <param name="transport">The byte stream to the server, such as a TCP connection's.</param>
    /// <param name="settings">What the ClientHello offers for each version.</param>
    /// <param name="random">The source of the random, the session ID, the key shares and CBC records' explicit IVs.</param>
    /// <param name="verifier">Judges the server's certificate chain.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The connected stream of the chosen version, or the failure.</returns>
    /// <exception cref="ArgumentException">The settings cannot drive a handshake.</exception>
    public static async Task<TlsConnectResult> ConnectAsync(
        Stream transport,
        TlsClientSettings settings,
        ITlsRandomSource random,
        IServerCertificateVerifier verifier,
        CancellationToken cancellationToken) =>
        await ConnectWithEarlyDataAsync(transport, settings, random, verifier, ReadOnlyMemory<byte>.Empty, cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Runs the handshake as <see cref="ConnectAsync" /> does, and sends <paramref name="earlyData" />
    /// as the application data the server reads first: as TLS 1.3 0-RTT early data when the
    /// hello offers it (<see cref="Tls13ClientConnection.ConnectWithEarlyDataAsync" />), and
    /// whatever the server did not accept, all of it when the server chose TLS 1.2, once the
    /// handshake completes and before the stream is returned.
    /// </summary>
    /// <param name="transport">The byte stream to the server, such as a TCP connection's.</param>
    /// <param name="settings">What the ClientHello offers for each version.</param>
    /// <param name="random">The source of the random, the session ID, the key shares and CBC records' explicit IVs.</param>
    /// <param name="verifier">Judges the server's certificate chain.</param>
    /// <param name="earlyData">The first application data to send, such as the request.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The connected stream of the chosen version, or the failure.</returns>
    /// <exception cref="ArgumentException">The settings cannot drive a handshake.</exception>
    public static async Task<TlsConnectResult> ConnectWithEarlyDataAsync(
        Stream transport,
        TlsClientSettings settings,
        ITlsRandomSource random,
        IServerCertificateVerifier verifier,
        ReadOnlyMemory<byte> earlyData,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();
        ServerHelloReplayStream replay = new(transport);
        Tls13ClientConnection tls13 = Tls13ClientConnection.Create(replay, settings.Tls13 with { LowerVersions = settings.Tls12 }, random, verifier, earlyData);
        await tls13.SendClientHelloAsync(cancellationToken).ConfigureAwait(false);
        bool serverChoseTls12 = await ReadsTls12ServerHelloAsync(replay, settings.Tls13.AppliesOpenSslRecordRules ? new OpenSslHandshakeRecordRules() : null, cancellationToken).ConfigureAwait(false);
        replay.Replay();
        if (!serverChoseTls12)
        {
            Tls13ConnectResult result = await tls13.CompleteAsync(replay, cancellationToken).ConfigureAwait(false);
            return new TlsConnectResult(result.Stream, null, result.Failure);
        }

        tls13.Abandon();
        Tls12ConnectResult tls12 = await Tls12ClientConnection.ContinueAsync(replay, settings.Tls12, random, verifier, tls13.SentClientHello, cancellationToken).ConfigureAwait(false);
        if (tls12.Stream is not null && !earlyData.IsEmpty)
        {
            await tls12.Stream.WriteAsync(earlyData, cancellationToken).ConfigureAwait(false);
        }

        return new TlsConnectResult(null, tls12.Stream, tls12.Failure);
    }

    // Reads plaintext handshake records until the first message is whole; false as soon as
    // what arrives is not a TLS 1.2-or-below ServerHello, so the TLS 1.3 client judges it.
    private static async Task<bool> ReadsTls12ServerHelloAsync(Stream transport, OpenSslHandshakeRecordRules? rules, CancellationToken cancellationToken)
    {
        List<byte> handshakeBytes = [];
        while (await ReadHandshakeFragmentAsync(transport, rules, cancellationToken).ConfigureAwait(false) is { } fragment)
        {
            handshakeBytes.AddRange(fragment);
            HandshakeMessageReadResult read = HandshakeMessageReader.Read(CollectionsMarshal.AsSpan(handshakeBytes), RefusalOfFirstMessage);
            if (read.Message is { } message)
            {
                return IsTls12ServerHello(message);
            }

            if (read.Alert is not null)
            {
                return false;
            }
        }

        return false;
    }

    // The next handshake record's fragment, empty for a record the rules pass over, or null for anything else.
    private static async Task<byte[]?> ReadHandshakeFragmentAsync(Stream transport, OpenSslHandshakeRecordRules? rules, CancellationToken cancellationToken)
    {
        if (await ReadPlaintextRecordAsync(transport, readsAlerts: rules is not null, cancellationToken).ConfigureAwait(false) is not var (type, fragment))
        {
            return null;
        }

        return rules is not null && IsPassedOver(rules, type, fragment) ? [] : type == TlsContentType.Handshake ? fragment : null;
    }

    // Whether the handshake goes on after the record; false too for one that ends it, which the TLS 1.3 client judges again.
    private static bool IsPassedOver(OpenSslHandshakeRecordRules rules, TlsContentType type, byte[] fragment)
    {
        try
        {
            if (rules.PassesOver(type, fragment.Length == 0))
            {
                return true;
            }

            if (type != TlsContentType.Alert)
            {
                return false;
            }

            OpenSslHandshakeRecordRules.CheckHoldsOneAlert(fragment);
            rules.ThrowUnlessPassedOver(fragment, isTls13Negotiated: false);
            return true;
        }
        catch (TlsAlertException)
        {
            return false;
        }
    }

    // One plaintext handshake record, or also an alert or change_cipher_spec one; null for any other, whose content is not
    // waited for, one too long, or the transport's end.
    private static async Task<(TlsContentType Type, byte[] Fragment)?> ReadPlaintextRecordAsync(Stream transport, bool readsAlerts, CancellationToken cancellationToken)
    {
        byte[] header = new byte[Tls13RecordProtection.RecordHeaderLength];
        int headerRead = await transport.ReadAtLeastAsync(header, header.Length, false, cancellationToken).ConfigureAwait(false);
        int length = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(3));
        if (headerRead < header.Length || !IsReadBeforeServerHello(header, readsAlerts) || length > Tls13RecordProtection.MaximumPlaintextLength)
        {
            return null;
        }

        byte[] fragment = new byte[length];
        int read = await transport.ReadAtLeastAsync(fragment, length, false, cancellationToken).ConfigureAwait(false);
        return read < length ? null : ((TlsContentType)header[0], fragment);
    }

    private static bool IsReadBeforeServerHello(byte[] header, bool readsAlerts) =>
        header[0] == (byte)TlsContentType.Handshake || (readsAlerts && IsAlertOrChangeCipherSpec(header));

    private static bool IsAlertOrChangeCipherSpec(byte[] header) =>
        (TlsContentType)header[0] is TlsContentType.Alert or TlsContentType.ChangeCipherSpec && header[1] == 3;

    // The server answers the ClientHello with a ServerHello; the TLS 1.3 client refuses anything else, and one too long, by the same rule.
    private static TlsAlertDescription? RefusalOfFirstMessage(HandshakeType type, int length) =>
        type == HandshakeType.ServerHello ? HandshakeMessageLimits.RefusalOf(type, length) : TlsAlertDescription.UnexpectedMessage;

    private static bool IsTls12ServerHello(HandshakeMessage message) =>
        ServerHello.Decode(message.Body) is { Succeeded: true } hello
        && hello.Value.Extensions.All(extension => extension.Type != TlsExtensionType.SupportedVersions);
}
