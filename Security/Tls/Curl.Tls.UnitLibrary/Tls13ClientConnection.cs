namespace Curl.Tls;

/// <summary>
/// Runs the TLS 1.3 client handshake over a caller's byte stream (RFC 8446 section 5):
/// the ClientHello in a plaintext record, the server's records read one at a time and
/// their handshake content handed to <see cref="Tls13ClientHandshake" />, the traffic
/// secrets it installs put in force, and the client's flight protected at its level. In
/// middlebox compatibility mode (<see cref="Tls13ClientSettings.SendLegacySessionId" />)
/// the client sends one <c>change_cipher_spec</c> record before its second flight
/// (appendix D.4); a server's <c>change_cipher_spec</c> of the single byte 1 is ignored
/// until the handshake completes.
/// </summary>
public sealed class Tls13ClientConnection
{
    private readonly Tls13ClientSettings settings;
    private readonly Tls13ClientHandshake handshake;
    private readonly Tls13RecordLayer layer;
    private bool clientHelloSent;
    private bool changeCipherSpecSent;
    private ReadOnlyMemory<byte> earlyData;
    private int earlyDataSent;
    private ushort receivedRecordVersion;

    // What OpenSSL makes of alerts and empty records; null to end the handshake at the first of either.
    private readonly OpenSslHandshakeRecordRules? recordRules;

    private Tls13ClientConnection(Tls13ClientSettings settings, Tls13ClientHandshake handshake, Stream transport)
    {
        this.settings = settings;
        this.handshake = handshake;
        recordRules = settings.AppliesOpenSslRecordRules ? new OpenSslHandshakeRecordRules() : null;
        layer = new Tls13RecordLayer(transport, handshake, ObservePostHandshakeFlight);
        handshake.MessageReceived = message => Observe(TlsTrafficDirection.Read, TlsContentType.Handshake, receivedRecordVersion, message);
    }

    // The answer to a post-handshake CertificateRequest (Certificate, CertificateVerify and Finished) goes to the
    // observer one message at a time, as the handshake's own flights do (STD-401).
    private void ObservePostHandshakeFlight(byte[] flight)
    {
        foreach (ReadOnlyMemory<byte> message in HandshakeMessagesOf(flight))
        {
            Observe(TlsTrafficDirection.Write, TlsContentType.Handshake, Tls13RecordProtection.LegacyRecordVersion, message.Span);
        }
    }

    /// <summary>
    /// Runs the handshake over <paramref name="transport" />. On success the returned
    /// stream owns the transport; on failure the alert has been sent (unless the server
    /// sent one or closed the transport) and the transport is left to the caller. Only
    /// cancellation and the transport's own failures are thrown.
    /// </summary>
    /// <param name="transport">The byte stream to the server, such as a TCP connection's.</param>
    /// <param name="settings">What the ClientHello offers.</param>
    /// <param name="random">The source of the random, the legacy session ID and the key shares.</param>
    /// <param name="verifier">Judges the server's certificate chain.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The connected stream, or the failure.</returns>
    /// <exception cref="ArgumentException">The settings offer a suite whose records cannot be protected yet (<see cref="Tls13RecordProtection.CanProtect" />).</exception>
    public static async Task<Tls13ConnectResult> ConnectAsync(
        Stream transport,
        Tls13ClientSettings settings,
        ITlsRandomSource random,
        IServerCertificateVerifier verifier,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(transport);
        return await Create(transport, settings, random, verifier).CompleteAsync(transport, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs the handshake as <see cref="ConnectAsync" /> does, and sends <paramref name="earlyData" />
    /// as application data the server reads first. When the ClientHello offers 0-RTT
    /// (<see cref="Tls13ClientSettings.OfferEarlyData" /> with a ticket that allows it), up to
    /// <see cref="Tls13ClientHandshake.MaxEarlyDataSize" /> bytes of it go out under the early
    /// traffic keys right after the hello (RFC 8446 section 2.3); whatever the server did not
    /// accept - all of it when it rejected early data - is sent once the handshake completes,
    /// before the stream is returned. <see cref="Tls13ClientHandshake.EarlyDataAccepted" />
    /// on the stream's handshake tells which happened.
    /// </summary>
    /// <param name="transport">The byte stream to the server, such as a TCP connection's.</param>
    /// <param name="settings">What the ClientHello offers.</param>
    /// <param name="random">The source of the random, the legacy session ID and the key shares.</param>
    /// <param name="verifier">Judges the server's certificate chain.</param>
    /// <param name="earlyData">The first application data to send, such as the request.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The connected stream, or the failure.</returns>
    /// <exception cref="ArgumentException">The settings offer a suite whose records cannot be protected yet (<see cref="Tls13RecordProtection.CanProtect" />).</exception>
    public static async Task<Tls13ConnectResult> ConnectWithEarlyDataAsync(
        Stream transport,
        Tls13ClientSettings settings,
        ITlsRandomSource random,
        IServerCertificateVerifier verifier,
        ReadOnlyMemory<byte> earlyData,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(transport);
        return await Create(transport, settings, random, verifier, earlyData).CompleteAsync(transport, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a connection that has sent nothing yet, for <see cref="TlsClientConnection" />
    /// to send its ClientHello, read the server's answer, and complete it or hand the hello
    /// to the TLS 1.2 client; <paramref name="earlyData" /> is the first application data,
    /// sent as 0-RTT early data when the hello offers it and otherwise once the handshake completes.
    /// </summary>
    /// <exception cref="ArgumentException">The settings offer a suite whose records cannot be protected yet, or cannot drive a handshake.</exception>
    internal static Tls13ClientConnection Create(Stream transport, Tls13ClientSettings settings, ITlsRandomSource random, IServerCertificateVerifier verifier, ReadOnlyMemory<byte> earlyData = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.CipherSuites.All(Tls13RecordProtection.CanProtect))
        {
            throw new ArgumentException("A TLS 1.3 connection over a byte stream offers only the GCM and ChaCha20-Poly1305 suites until AES-CCM is built.", nameof(settings));
        }

        return new(settings, new Tls13ClientHandshake(settings, random, verifier), transport) { earlyData = earlyData };
    }

    /// <summary>Gets the ClientHello <see cref="SendClientHelloAsync" /> sent.</summary>
    internal ClientHello SentClientHello => handshake.SentClientHello!;

    /// <summary>Starts the handshake and sends the ClientHello, then as much early data as the ticket allows when 0-RTT is offered.</summary>
    internal async Task SendClientHelloAsync(CancellationToken cancellationToken)
    {
        await ApplyAsync(handshake.Start(), cancellationToken).ConfigureAwait(false);
        if (!handshake.EarlyDataOffered || earlyData.IsEmpty)
        {
            return;
        }

        earlyDataSent = (int)Math.Min((uint)earlyData.Length, handshake.MaxEarlyDataSize);
        await SendChangeCipherSpecOnceAsync(cancellationToken).ConfigureAwait(false);
        await layer.SendAsync(TlsEncryptionLevel.EarlyData, TlsContentType.ApplicationData, earlyData[..earlyDataSent], Tls13RecordProtection.LegacyRecordVersion, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs the handshake to its end, starting it first unless <see cref="SendClientHelloAsync" />
    /// already has; on success the stream owns <paramref name="transport" />.
    /// </summary>
    internal async Task<Tls13ConnectResult> CompleteAsync(Stream transport, CancellationToken cancellationToken)
    {
        TlsHandshakeFailure? failure = await HandshakeAsync(cancellationToken).ConfigureAwait(false);
        if (failure is not null)
        {
            Abandon();
            return new Tls13ConnectResult(null, failure);
        }

        Tls13ClientStream stream = new(transport, layer, handshake);
        int accepted = handshake.EarlyDataAccepted ? earlyDataSent : 0;
        if (accepted < earlyData.Length)
        {
            // RFC 8446 section 4.2.10: early data the server rejected is sent again as ordinary application data.
            await stream.WriteAsync(earlyData[accepted..], cancellationToken).ConfigureAwait(false);
        }

        return new Tls13ConnectResult(stream, null);
    }

    /// <summary>Zeroes the keys and key shares of a connection that will not complete.</summary>
    internal void Abandon()
    {
        layer.Dispose();
        handshake.Dispose();
    }

    private static void CheckCompatibilityChangeCipherSpec(ReadOnlySpan<byte> fragment)
    {
        if (fragment is not [1])
        {
            throw new TlsAlertException(TlsAlertDescription.UnexpectedMessage, false);
        }
    }

    private static void CheckHandshakeFragment(ReadOnlySpan<byte> fragment)
    {
        if (fragment.IsEmpty)
        {
            throw new TlsAlertException(TlsAlertDescription.UnexpectedMessage, false) { IsUnacceptableRecord = true };
        }
    }

    private async Task<TlsHandshakeFailure?> HandshakeAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await ExchangeAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (TlsAlertException alert) when (alert.IsFromServer)
        {
            return new TlsHandshakeFailure(alert.Alert, null) { Origin = TlsHandshakeFailureOrigin.AlertReceived, ServerAlertWasWarning = alert.IsWarning, ReceivedMalformedRecord = alert.IsMalformedRecord, MalformedRecordContentType = alert.MalformedRecordContentType };
        }
        catch (TlsAlertException alert)
        {
            await layer.SendAlertAsync(alert.Alert, cancellationToken).ConfigureAwait(false);
            return new TlsHandshakeFailure(alert.Alert, null) { ReadFault = alert.ReadFault, ReceivedMalformedRecord = alert.IsMalformedRecord, ReceivedRecordVersionAboveTls = alert.IsRecordVersionAboveTls, MalformedRecordContentType = alert.MalformedRecordContentType, ReceivedUnacceptableRecord = alert.IsUnacceptableRecord, ReceivedRecordOfAnotherMajorVersion = alert.IsRecordOfAnotherMajorVersion };
        }
    }

    private TlsHandshakeFailure TransportClosedFailure() =>
        new(TlsAlertDescription.CloseNotify, null) { Origin = TlsHandshakeFailureOrigin.TransportClosed, ClosedInsideRecordOrMessage = layer.EndedInsideRecord || handshake.HoldsPartialMessage };

    private async Task<TlsHandshakeFailure?> ExchangeAsync(CancellationToken cancellationToken)
    {
        await SendClientHelloUnlessSentAsync(cancellationToken).ConfigureAwait(false);
        while (!handshake.IsComplete)
        {
            byte[]? record = await layer.ReceiveAsync(cancellationToken).ConfigureAwait(false);
            if (record is null)
            {
                return TransportClosedFailure();
            }

            Tls13HandshakeOutput? output = Receive(record);
            if (output is not null)
            {
                await ApplyServerFlightAsync(output, cancellationToken).ConfigureAwait(false);
            }

            if (output?.Failure is { } failure)
            {
                await layer.SendAlertAsync(failure.Alert, cancellationToken).ConfigureAwait(false);
                return failure;
            }
        }

        return null;
    }

    // TlsClientConnection sends the hello before it knows which version the server picks.
    private Task SendClientHelloUnlessSentAsync(CancellationToken cancellationToken) =>
        clientHelloSent ? Task.CompletedTask : SendClientHelloAsync(cancellationToken);

    /// <summary>Takes one record from the server; returns what the handshake asks for, or <see langword="null" /> for an ignored <c>change_cipher_spec</c>, alert or empty record.</summary>
    private Tls13HandshakeOutput? Receive(byte[] record)
    {
        TlsContentType type = (TlsContentType)record[0];
        ReadOnlySpan<byte> fragment = record.AsSpan(Tls13RecordProtection.RecordHeaderLength);
        receivedRecordVersion = System.Buffers.Binary.BinaryPrimitives.ReadUInt16BigEndian(record.AsSpan(1));
        if (PassesOverPlaintextRecord(type, fragment.IsEmpty))
        {
            return null;
        }

        if (type == TlsContentType.ChangeCipherSpec)
        {
            CheckCompatibilityChangeCipherSpec(fragment);
            Observe(TlsTrafficDirection.Read, TlsContentType.ChangeCipherSpec, receivedRecordVersion, fragment);
            return null;
        }

        if (layer.IsReadProtected)
        {
            return type == TlsContentType.ApplicationData
                ? ReceiveContent(layer.Open(record))
                : throw new TlsAlertException(TlsAlertDescription.UnexpectedMessage, false);
        }

        return ReceivePlaintext(type, fragment);
    }

    private bool PassesOverPlaintextRecord(TlsContentType type, bool isEmpty) =>
        !layer.IsReadProtected && recordRules is not null && recordRules.PassesOver(type, isEmpty);

    private Tls13HandshakeOutput? ReceivePlaintext(TlsContentType type, ReadOnlySpan<byte> fragment) =>
        fragment.Length > Tls13RecordProtection.MaximumPlaintextLength
            ? throw new TlsAlertException(TlsAlertDescription.RecordOverflow, false) { IsUnacceptableRecord = true }
            : ReceiveContent(new Tls13RecordContent(type, fragment.ToArray()));
    private Tls13HandshakeOutput? ReceiveContent(Tls13RecordContent content)
    {
        switch (content.Type)
        {
            case TlsContentType.Handshake:
                CheckHandshakeFragment(content.Content);
                return handshake.Receive(layer.ReadLevel, content.Content);
            case TlsContentType.Alert:
                ReceiveAlert(content.Content);
                return null;
            default:
                throw new TlsAlertException(TlsAlertDescription.UnexpectedMessage, false) { IsUnacceptableRecord = true };
        }
    }

    // Returns only for an alert the record rules let the handshake go on after.
    private void ReceiveAlert(byte[] content)
    {
        if (recordRules is null)
        {
            Observe(TlsTrafficDirection.Read, TlsContentType.Alert, receivedRecordVersion, content);
            throw TlsAlertRecord.FromServer(content);
        }

        OpenSslHandshakeRecordRules.CheckHoldsOneAlert(content);
        Observe(TlsTrafficDirection.Read, TlsContentType.Alert, receivedRecordVersion, content);
        recordRules.ThrowUnlessPassedOver(content, isTls13Negotiated: layer.IsReadProtected);
    }

    // Accepted early data went out before the server answered, so the server may have sent its response and closed
    // before this last flight reaches it (nginx does for "Connection: close"). The flight then fails, but the server
    // is authenticated and its response has arrived, so the stream is returned for it to be read (BL-7169).
    private async Task ApplyServerFlightAsync(Tls13HandshakeOutput output, CancellationToken cancellationToken)
    {
        try
        {
            await ApplyAsync(output, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException) when (handshake.EarlyDataAccepted && earlyDataSent == earlyData.Length)
        {
        }
    }

    private async Task ApplyAsync(Tls13HandshakeOutput output, CancellationToken cancellationToken)
    {
        foreach (Tls13TrafficSecret secret in output.SecretsInstalled)
        {
            layer.Install(secret);
        }

        foreach (TlsHandshakeBytes bytes in output.BytesToSend)
        {
            await SendAsync(bytes, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>In middlebox compatibility mode, sends the one <c>change_cipher_spec</c> before the first record after the first ClientHello (RFC 8446 appendix D.4).</summary>
    private async Task SendChangeCipherSpecOnceAsync(CancellationToken cancellationToken)
    {
        if (settings.SendLegacySessionId && !changeCipherSpecSent)
        {
            changeCipherSpecSent = true;
            Observe(TlsTrafficDirection.Write, TlsContentType.ChangeCipherSpec, Tls13RecordProtection.LegacyRecordVersion, [1]);
            await layer.SendAsync(TlsEncryptionLevel.Initial, TlsContentType.ChangeCipherSpec, new byte[] { 1 }, Tls13RecordProtection.LegacyRecordVersion, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task SendAsync(TlsHandshakeBytes bytes, CancellationToken cancellationToken)
    {
        bool isFirstClientHello = !clientHelloSent;
        if (!isFirstClientHello)
        {
            await SendChangeCipherSpecOnceAsync(cancellationToken).ConfigureAwait(false);
        }

        ushort recordVersion = isFirstClientHello ? settings.ClientHelloRecordVersion : Tls13RecordProtection.LegacyRecordVersion;
        foreach (ReadOnlyMemory<byte> message in HandshakeMessagesOf(bytes.Bytes))
        {
            Observe(TlsTrafficDirection.Write, TlsContentType.Handshake, recordVersion, message.Span);
        }

        await layer.SendAsync(bytes.Level, TlsContentType.Handshake, bytes.Bytes, recordVersion, cancellationToken).ConfigureAwait(false);
        clientHelloSent = true;
    }

    // A flight the handshake builds can hold several messages (Certificate, CertificateVerify and Finished), which
    // the observer is told one at a time, as the server's are; each starts with its 4-byte header (RFC 8446 section 4).
    private static IEnumerable<ReadOnlyMemory<byte>> HandshakeMessagesOf(byte[] flight)
    {
        const int HeaderLength = 4;
        int start = 0;
        while (start < flight.Length)
        {
            int length = HeaderLength + ((flight[start + 1] << 16) | (flight[start + 2] << 8) | flight[start + 3]);
            yield return flight.AsMemory(start, length);
            start += length;
        }
    }

    private void Observe(TlsTrafficDirection direction, TlsContentType contentType, ushort recordVersion, ReadOnlySpan<byte> message) =>
        settings.HandshakeMessageObserver?.Invoke(direction, contentType, recordVersion, message);
}
