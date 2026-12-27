namespace Curl.Tls;

/// <summary>
/// Runs the TLS 1.2, 1.1 and 1.0 client handshake over a caller's byte stream (RFC 5246
/// sections 6 and 7): the ClientHello in a plaintext record, the server's records read
/// one at a time with their handshake content handed to <see cref="Tls12ClientHandshake" />
/// (which frames messages that span records) and its ChangeCipherSpec switching the read
/// state, and the client's messages written in order, the write state switched after its
/// own ChangeCipherSpec. A received alert ends the handshake. A connected
/// <see cref="Tls12ClientStream" /> renegotiates through the same connection.
/// </summary>
public sealed class Tls12ClientConnection
{
    private readonly Tls12ClientSettings settings;
    private readonly ITlsRandomSource random;
    private readonly Tls12RecordLayer layer;
    private Tls12ClientHandshake handshake;
    private bool clientHelloSent;
    private Action<byte[]>? applicationDataReceived;
    private ushort receivedRecordVersion;

    // What OpenSSL makes of alerts and empty records; null to end the handshake at the first alert.
    private readonly OpenSslHandshakeRecordRules? recordRules;

    private Tls12ClientConnection(Tls12ClientSettings settings, ITlsRandomSource random, Tls12ClientHandshake handshake, Stream transport)
    {
        this.settings = settings;
        this.random = random;
        recordRules = settings.AppliesOpenSslRecordRules ? new OpenSslHandshakeRecordRules() : null;
        layer = new Tls12RecordLayer(transport, settings.ClientHelloRecordVersion);
        this.handshake = Observed(handshake);
    }

    /// <summary>Gets the handshake the connection runs, or the one that completed last.</summary>
    internal Tls12ClientHandshake Handshake => handshake;

    /// <summary>
    /// Runs the handshake over <paramref name="transport" />. On success the returned
    /// stream owns the transport; on failure the alert has been sent (unless the server
    /// sent one or closed the transport) and the transport is left to the caller. Only
    /// cancellation and the transport's own failures are thrown.
    /// </summary>
    /// <param name="transport">The byte stream to the server, such as a TCP connection's.</param>
    /// <param name="settings">What the ClientHello offers.</param>
    /// <param name="random">The source of the random, the session ID, the key shares and CBC records' explicit IVs.</param>
    /// <param name="verifier">Judges the server's certificate chain.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The connected stream, or the failure.</returns>
    /// <exception cref="ArgumentException">The settings cannot drive a handshake.</exception>
    public static async Task<Tls12ConnectResult> ConnectAsync(
        Stream transport,
        Tls12ClientSettings settings,
        ITlsRandomSource random,
        IServerCertificateVerifier verifier,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(transport);
        Tls12ClientConnection connection = new(settings, random, new Tls12ClientHandshake(settings, random, verifier), transport);
        return await connection.CompleteAsync(transport, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs the handshake over <paramref name="transport" /> from a ClientHello
    /// <see cref="TlsClientConnection" /> already sent offering TLS 1.3 and these settings'
    /// versions (<see cref="Tls12ClientHandshake.StartFrom" />), as <see cref="ConnectAsync" /> does otherwise.
    /// </summary>
    internal static Task<Tls12ConnectResult> ContinueAsync(
        Stream transport,
        Tls12ClientSettings settings,
        ITlsRandomSource random,
        IServerCertificateVerifier verifier,
        ClientHello sent,
        CancellationToken cancellationToken)
    {
        Tls12ClientConnection connection = new(settings, random, new Tls12ClientHandshake(settings, random, verifier), transport) { clientHelloSent = true };
        connection.handshake.StartFrom(sent);
        return connection.CompleteAsync(transport, cancellationToken);
    }

    /// <summary>
    /// Renegotiates the connected session at the server's HelloRequest, as OpenSSL does inside <c>SSL_read</c>: a new
    /// handshake under the records' current protection, its own keys in force from each side's ChangeCipherSpec.
    /// The alert of a failure is left to the caller to send.
    /// </summary>
    /// <param name="helloRequest">The HelloRequest message received.</param>
    /// <param name="receiveApplicationData">Takes the application data the server sends before its ServerHello.</param>
    /// <param name="cancellationToken">Cancels the renegotiation, which leaves the connection unusable.</param>
    /// <returns><see langword="false" /> when the transport ended first; <see langword="true" /> when the renegotiation completed.</returns>
    /// <exception cref="TlsAlertException">The renegotiation failed.</exception>
    internal async Task<bool> RenegotiateAsync(byte[] helloRequest, Action<byte[]> receiveApplicationData, CancellationToken cancellationToken)
    {
        Observe(TlsTrafficDirection.Read, TlsContentType.Handshake, (ushort)handshake.Version!.Value, helloRequest);
        handshake = Observed(handshake.CreateRenegotiation());
        clientHelloSent = false;
        applicationDataReceived = receiveApplicationData;
        TlsHandshakeFailure? failure = await ExchangeAsync(cancellationToken).ConfigureAwait(false);
        return failure switch
        {
            null => true,
            { Origin: TlsHandshakeFailureOrigin.TransportClosed } => false,
            _ => throw new TlsAlertException(failure.Alert, false) { IsMessageRefusedByHeader = failure.MessageRefusedByHeader, ReadFault = failure.ReadFault },
        };
    }

    private Tls12ClientHandshake Observed(Tls12ClientHandshake started)
    {
        started.MessageReceived = message => Observe(TlsTrafficDirection.Read, TlsContentType.Handshake, receivedRecordVersion, message);
        return started;
    }

    private async Task<Tls12ConnectResult> CompleteAsync(Stream transport, CancellationToken cancellationToken)
    {
        TlsHandshakeFailure? failure = await HandshakeAsync(cancellationToken).ConfigureAwait(false);
        if (failure is not null)
        {
            layer.Dispose();
            return new Tls12ConnectResult(null, failure);
        }

        return new Tls12ConnectResult(new Tls12ClientStream(transport, layer, this), null);
    }

    private async Task<TlsHandshakeFailure?> HandshakeAsync(CancellationToken cancellationToken)
    {
        try
        {
            TlsHandshakeFailure? failure = await ExchangeAsync(cancellationToken).ConfigureAwait(false);
            if (failure is { Origin: TlsHandshakeFailureOrigin.AlertSent })
            {
                await layer.SendAlertAsync(failure.Alert, cancellationToken).ConfigureAwait(false);
            }

            return failure;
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

    // A failure the handshake itself found is returned with its alert not yet sent.
    private async Task<TlsHandshakeFailure?> ExchangeAsync(CancellationToken cancellationToken)
    {
        await SendClientHelloUnlessSentAsync(cancellationToken).ConfigureAwait(false);
        while (!handshake.IsComplete)
        {
            Tls12RecordContent? record = await layer.ReceiveAsync(cancellationToken).ConfigureAwait(false);
            if (record is null)
            {
                return TransportClosedFailure();
            }

            Tls12HandshakeOutput output = Receive(record);
            if (handshake.Version is { } version)
            {
                layer.FixVersion(version);
            }

            // What the handshake made before it failed goes out before the alert: the Certificate of a key that then cannot sign.
            await SendAsync(output, cancellationToken).ConfigureAwait(false);
            if (output.Failure is { } failure)
            {
                return failure;
            }
        }

        return null;
    }

    // TlsClientConnection sent the hello already when the server picked TLS 1.2 or below.
    private Task SendClientHelloUnlessSentAsync(CancellationToken cancellationToken) =>
        clientHelloSent ? Task.CompletedTask : SendAsync(handshake.Start(), cancellationToken);

    private Tls12HandshakeOutput Receive(Tls12RecordContent record)
    {
        receivedRecordVersion = record.RecordVersion;
        if (RecordRulesOfFirstHandshake is { } rules && PassesOver(rules, record))
        {
            return handshake.ReceiveHandshake([]);
        }

        switch (record.Type)
        {
            case TlsContentType.Handshake:
                return handshake.ReceiveHandshake(record.Content);
            case TlsContentType.ChangeCipherSpec:
                Observe(TlsTrafficDirection.Read, TlsContentType.ChangeCipherSpec, receivedRecordVersion, record.Content);
                return ReceiveChangeCipherSpec(record.Content);
            case TlsContentType.Alert:
                ObserveAlertInFirstHandshake(record.Content);
                throw TlsAlertRecord.FromServer(record.Content);
            default:
                return ReceiveApplicationData(record.Content);
        }
    }

    // A renegotiation ends at the first alert: what OpenSSL makes of a warning there was not measured.
    private OpenSslHandshakeRecordRules? RecordRulesOfFirstHandshake => applicationDataReceived is null ? recordRules : null;

    // Whether the record is an empty one, or an alert, the handshake goes on after.
    private bool PassesOver(OpenSslHandshakeRecordRules rules, Tls12RecordContent record)
    {
        if (rules.PassesOver(record.Type, record.Content.Length == 0))
        {
            return true;
        }

        if (record.Type != TlsContentType.Alert)
        {
            return false;
        }

        OpenSslHandshakeRecordRules.CheckHoldsOneAlert(record.Content);
        Observe(TlsTrafficDirection.Read, TlsContentType.Alert, receivedRecordVersion, record.Content);
        rules.ThrowUnlessPassedOver(record.Content, isTls13Negotiated: false);
        return true;
    }

    // An alert that ends a renegotiation fails a read of the stream, whose reader traces it as any other alert it reads.
    private void ObserveAlertInFirstHandshake(byte[] content)
    {
        if (applicationDataReceived is null)
        {
            Observe(TlsTrafficDirection.Read, TlsContentType.Alert, receivedRecordVersion, content);
        }
    }

    // What the server sent before it read a renegotiation's ClientHello still arrives, as OpenSSL accepts it, up to the ServerHello.
    private Tls12HandshakeOutput ReceiveApplicationData(byte[] content)
    {
        if (applicationDataReceived is null || handshake.Version is not null)
        {
            throw new TlsAlertException(TlsAlertDescription.UnexpectedMessage, false) { IsUnacceptableRecord = true };
        }

        applicationDataReceived(content);
        return handshake.ReceiveHandshake([]);
    }

    private Tls12HandshakeOutput ReceiveChangeCipherSpec(byte[] content)
    {
        Tls12HandshakeOutput output = handshake.ReceiveChangeCipherSpec(content);
        if (output.Failure is null)
        {
            layer.SwitchReadState(Tls12RecordReadState.Create(handshake.RecordProtection!, handshake.KeyBlock!.ServerWrite));
        }

        return output;
    }

    private async Task SendAsync(Tls12HandshakeOutput output, CancellationToken cancellationToken)
    {
        for (int index = 0; index < output.MessagesToSend.Count; index++)
        {
            Tls12OutgoingMessage message = output.MessagesToSend[index];
            Observe(TlsTrafficDirection.Write, message.ContentType, (ushort)(handshake.Version ?? settings.ClientHelloRecordVersion), message.Bytes);
            await layer.SendAsync(message.ContentType, message.Bytes, endsFlight: index == output.MessagesToSend.Count - 1, cancellationToken).ConfigureAwait(false);
            if (message.ContentType == TlsContentType.ChangeCipherSpec)
            {
                layer.SwitchWriteState(Tls12RecordWriteState.Create(handshake.RecordProtection!, handshake.KeyBlock!.ClientWrite, random, settings.InsertEmptyFragment));
            }
        }
    }

    private void Observe(TlsTrafficDirection direction, TlsContentType contentType, ushort recordVersion, ReadOnlySpan<byte> message) =>
        settings.HandshakeMessageObserver?.Invoke(direction, contentType, recordVersion, message);
}
