using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The <see cref="IConnection" /> <see cref="HandBuiltTlsProvider" /> returns: application data
/// through the hand-built client's stream, the end points of the plaintext connection under it.
/// A read returns 0 at the server's <c>close_notify</c>, and fails with
/// <see cref="MissingCloseNotifyException" /> when the connection ends without one, as every
/// curl build fails it (ADR-0221). <see cref="ClearTlsAsync" /> clears TLS for FTP's <c>CCC</c>
/// as <see cref="SslStreamConnection" /> does (ADR-0280).
/// </summary>
/// <param name="tlsStream">
/// The hand-built client's connected stream, a <see cref="Tls13ClientStream" /> or a
/// <see cref="Tls12ClientStream" />.
/// </param>
/// <param name="plaintext">The connection the handshake ran over.</param>
/// <param name="clientCertificate">
/// The <c>--cert</c> certificate, or the certificates <c>--ssl-auto-client-cert</c> chose among
/// (<see cref="AutomaticClientCertificateChoice" />), disposed with the connection.
/// </param>
/// <param name="missingCloseNotifyMessage">The message a read fails with when <c>close_notify</c> never came.</param>
/// <param name="matchesOpenSslBuild">
/// Whether <see cref="ClearTlsAsync" /> sends <c>close_notify</c> first only when asked, as curl's
/// OpenSSL build does, or, <see langword="false" />, always first, as curl 8.22.0's Schannel build
/// does; either clears TLS once the server's <c>close_notify</c> has arrived (ADR-1261).
/// </param>
internal sealed class HandBuiltTlsConnection(
    Stream tlsStream,
    IConnection plaintext,
    IDisposable? clientCertificate,
    string missingCloseNotifyMessage,
    bool matchesOpenSslBuild) : IConnection
{
    private long _postHandshakeMessagesReported;

    private bool _tlsEnded;

    private bool _closeNotifyReported;

    private bool _shutdownReported;

    private bool _closeNotifyTraced;

    /// <summary>
    /// Gets where the OpenSSL build's <c>-v</c> trace of the alerts a read takes in is reported, or <see langword="null" />
    /// to report none: the Schannel build words them through <see cref="TicketEvents" /> (STD-401).
    /// </summary>
    internal ITransferEvents? TraceEvents { get; init; }

    /// <summary>Gets the negotiated version, by its wire code point, the OpenSSL trace's alert lines carry.</summary>
    internal int TraceWireVersion { get; init; }

    /// <summary>
    /// Gets where each TLS 1.3 <c>NewSessionTicket</c> a read takes in is reported, as a received
    /// <c>NewSessionTicket</c> <see cref="TlsMessageEvent" />, or <see langword="null" /> to report
    /// none: the Schannel build reports them, as <see cref="SslStreamConnection" /> does (BL-1096).
    /// </summary>
    internal ITransferEvents? TicketEvents { get; init; }

    /// <summary>
    /// Gets the check run after a read that returned data: whether the transport already holds bytes. When it does,
    /// the next record is taken in before the read returns, so the server's <c>close_notify</c> sent right after the
    /// data is reported with the read that holds the data, as the Schannel build reports it (STD-343).
    /// </summary>
    internal Func<IConnection, bool> HasUnreadTransportBytes { get; init; } = SocketHasUnreadBytes;

    /// <summary>Asks the socket under a plain connection whether it holds bytes nobody has read.</summary>
    /// <param name="connection">The connection the TLS handshake ran over.</param>
    /// <returns><see langword="true" /> when the connection is plain, has a socket and holds unread bytes.</returns>
    [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
    internal static bool SocketHasUnreadBytes(IConnection connection)
    {
        if (connection.IsSecure || connection.SocketHandle is not { } handle)
        {
            return false;
        }

        try
        {
            using Socket socket = new(new System.Net.Sockets.SafeSocketHandle(handle, ownsHandle: false));
            return socket.Available > 0;
        }
        catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
        {
            return false;
        }
    }

    /// <summary>
    /// Gets the message each ticket is reported as, which names the handshake the Schannel build checks the
    /// certificate of again when it renegotiates for the ticket (BL-6395).
    /// </summary>
    internal TlsMessageEvent TicketMessage { get; init; } = SessionTicketRecordDetector.NewSessionTicketReceived;

    /// <summary>
    /// Gets the message a read fails with when the server's alert ends it, or <see langword="null" />
    /// for the OpenSSL build's <c>SSL_read</c> text for a fatal alert, written under <c>-v</c> too, a warning alert
    /// escaping as it is (BL-5330, STD-401).
    /// </summary>
    internal string? AlertReadFailureMessage { get; init; }

    /// <summary>
    /// Gets the stream asked, after the server's alert, whether a reset follows it, in which case the Schannel build, reading later,
    /// prints the aborted receive instead of <see cref="AlertReadFailureMessage" />; <see langword="null" /> to print the latter (STD-408).
    /// </summary>
    internal ConnectionStream? ResetAfterAlertTransport { get; init; }

    /// <summary>
    /// Gets the stream under TLS, whose read-ahead may hold bytes the server sent that the connection no longer has, or
    /// <see langword="null" /> when nothing reads ahead.
    /// </summary>
    internal ConnectionStream? ReadAheadTransport { get; init; }

    private async ValueTask<bool> TransportHoldsMoreAsync() =>
        HasUnreadTransportBytes(plaintext)
        || (ReadAheadTransport is not null && !(await ReadAheadTransport.PeekReadAheadBytesAsync(1).ConfigureAwait(false)).IsEmpty);

    /// <summary>Gets the clock <see cref="SslStreamConnection.AlertResetWait" /> is measured on.</summary>
    internal TimeProvider Clock { get; init; } = TimeProvider.System;

    public bool IsSecure => true;

    public EndPoint? RemoteEndPoint => plaintext.RemoteEndPoint;

    public EndPoint? LocalEndPoint => plaintext.LocalEndPoint;

    public nint? SocketHandle => plaintext.SocketHandle;

    /// <inheritdoc />
    public TlsSessionPeer? TlsSessionPeer => plaintext.TlsSessionPeer;

    public bool HasPeerClosed => plaintext.HasPeerClosed;

    public bool HasInputPending => plaintext.HasInputPending;

    /// <exception cref="MissingCloseNotifyException">The connection ended without <c>close_notify</c>.</exception>
    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        int read;
        try
        {
            read = await ReadTlsAsync(buffer, cancellationToken).ConfigureAwait(false);
        }
        catch (TlsAlertException alert) when (alert.IsFromServer && AlertReadFailureMessage is null)
        {
            ReportAlertReceivedInOpenSslTrace(alert);
            if (alert.IsWarning)
            {
                // A warning alert's SSL_read text is unmeasured, so it escapes as it is (BL-5330).
                throw;
            }

            throw OpenSslAlertReadFailure(alert.Alert);
        }
        catch (TlsAlertException alert) when (!alert.IsFromServer && AlertReadFailureMessage is null && TlsFailureMessages.OpenSslHandBuiltRefusalReadFailure(alert) is { } recordFailure)
        {
            ReportAlertSentInOpenSslTrace(alert.Alert);
            TraceEvents?.ReportInfo(recordFailure);
            throw TransferTlsRefusal.Note(new MissingCloseNotifyException(recordFailure));
        }
        catch (TlsAlertException alert) when (alert.IsFromServer)
        {
            ReportAlertReceivedInOpenSslTrace(alert);
            throw SslStreamConnection.AlertReadFailureOf(await AlertReadFailureAsync(alert.Alert, AlertReadFailureMessage!, cancellationToken).ConfigureAwait(false));
        }

        ThrowWhenEndedWithoutCloseNotify(read, buffer.IsEmpty);
        ReportCloseNotifyInOpenSslTrace(read, buffer.IsEmpty);
        var tookInNextRecord = await TakeInNextRecordWhenTransportHoldsMoreAsync(read, cancellationToken).ConfigureAwait(false);
        ReportNewTickets();
        ReportCloseNotifyTakenInAhead(tookInNextRecord);
        ReportShutdownAtCloseNotify(read, buffer.IsEmpty);
        return read;
    }

    // The message a read the server's alert ended fails with: the aborted receive when a reset follows the alert and the
    // Schannel build, reading later, finds the alert discarded (STD-408); else the alert's own message.
    private async ValueTask<string> AlertReadFailureAsync(TlsAlertDescription alert, string alertReadFailureMessage, CancellationToken cancellationToken)
    {
        var lostToReset = ResetAfterAlertTransport is not null && await ResetAfterAlertTransport.EndsInResetAsync(SslStreamConnection.AlertResetWait, Clock, cancellationToken).ConfigureAwait(false);
        var failureText = TlsFailureMessages.SchannelReceiveTextAfter(lostToReset ? TlsFailureMessages.SchannelAbortedReadFailure : SchannelAlertText(alert, alertReadFailureMessage), _sentAnything);
        if (!TlsFailureMessages.IsReceiveFailure(failureText))
        {
            // failf writes the text under -v as well (STD-441); an aborted receive's line comes from its reader.
            TicketEvents?.ReportInfo(failureText);
        }

        return failureText;
    }

    private bool _plaintextReceived;

    // Whether anything was written, which decides how a refused handshake's lost receive is worded (BL-7631).
    private bool _sentAnything;

    /// <summary>
    /// Gets whether the connection is TLS 1.2 and the server asked for a client certificate. Until plaintext comes, curl's
    /// Schannel build then names whichever alert ends a read <c>SEC_E_DECRYPT_FAILURE</c>, and ends with a send that met
    /// the server's reset, exit 55 (measured with curl 8.24.0, BL-7630).
    /// </summary>
    internal bool Tls12CertificateRequested { get; init; }

    private bool MayBeRefusedOverTls12 => Tls12CertificateRequested && !_plaintextReceived;

    // A send met the reset of a server that may have refused the certificate. A response already waiting is still read, but
    // the reset, or the alert before it, is no reason of its own: the failed send stays the transfer's (BL-7630, BL-7638).
    private bool _requestMetReset;

    private bool IsOnlyTheFailedSendLeft => _requestMetReset && !_plaintextReceived;

    // A socket error before any plaintext, met by the read-ahead of -k, ends curl's Schannel build with the failed receive even
    // where its request met the reset too, exit 56, as SslStreamConnection has it (BL-7416).
    private async ValueTask<int> ReadTlsAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        try
        {
            var read = await tlsStream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            _plaintextReceived |= read > 0;
            return read;
        }
        catch (Exception failure) when (IsOnlyTheFailedSendLeft && failure is IOException or TlsAlertException)
        {
            throw new RequestMetResetException(failure);
        }
        catch (IOException failure) when (MetByTheReadAhead(failure) is { } received)
        {
            // Only the Schannel build reads ahead.
            throw new MissingCloseNotifyException(received) { VerboseLines = SslStreamConnection.SchannelReceiveErrorLines, ReadFailure = failure };
        }
        catch (IOException failure) when (failure.InnerException is SocketException socketError)
        {
            throw SocketReceiveFailed(failure, socketError);
        }
    }

    // A socket error under TLS carries the build's own -v lines (measured with curl 8.24.0, BL-7597): Schannel's one, or
    // SSL_read's and, for a write refused after it, SSL_write's. No close_notify follows it.
    private TlsReceiveResetException SocketReceiveFailed(IOException failure, SocketException socketError)
    {
        if (!matchesOpenSslBuild)
        {
            return new TlsReceiveResetException(failure, SslStreamConnection.SchannelReceiveErrorLines);
        }

        _tlsEnded = true;
        var words = CurlSocketErrorText.Words(socketError, isWindows: false);
        return new TlsReceiveResetException(failure, [string.Create(CultureInfo.InvariantCulture, $"OpenSSL SSL_read: {words}, errno {socketError.NativeErrorCode}")])
        {
            RefusedSendVerboseLines = [TlsFailureMessages.OpenSslWriteAfterResetFailure],
            RefusedSendRecordHeader = TraceEvents is null ? null : RefusedSendRecordHeader(),
        };
    }

    // The header of the record curl's HTTP/2 tries to send after a reset, a frame of 13 bytes: 30 bytes long under TLS 1.3
    // and 37 under TLS 1.2 (measured with curl 8.24.0 and AES-GCM, BL-7604).
    private TlsMessageEvent RefusedSendRecordHeader() => new()
    {
        ProtocolVersion = TraceWireVersion,
        ContentType = Protocol.Abstractions.TlsContentType.RecordHeader,
        Sent = true,
        Bytes = new byte[] { 23, 3, 3, 0, (byte)(TraceWireVersion == Tls13WireVersion ? 30 : 37) },
    };

    private string? MetByTheReadAhead(IOException failure) =>
        ReadAheadTransport is { ReadsAhead: true } && !_plaintextReceived ? CurlSocketErrorText.ReceiveFailure(failure, !matchesOpenSslBuild) : null;

    // Schannel turns the alert into the status it has for it in a handshake too (curl 8.24.0, BL-7389, BL-7586), but over TLS 1.2,
    // after a certificate request, into SEC_E_DECRYPT_FAILURE (BL-7630); an aborted receive stays as it is.
    private string SchannelAlertText(TlsAlertDescription alert, string alertReadFailureMessage) =>
        alertReadFailureMessage == TlsFailureMessages.SchannelAbortedReadFailure ? alertReadFailureMessage
            : MayBeRefusedOverTls12 ? TlsFailureMessages.SchannelTls12RefusalReadFailure
            : SchannelReceivedAlertStatuses.FatalReadAlertLine(alert) ?? alertReadFailureMessage;

    // The OpenSSL build fails the read with SSL_read's error string for the alert, which its failf also writes under -v,
    // right after the alert's own trace line (measured with curl 8.23.0, STD-401).
    private MissingCloseNotifyException OpenSslAlertReadFailure(TlsAlertDescription alert)
    {
        var message = TlsFailureMessages.OpenSslHandBuiltAlertReadFailure(alert);
        TraceEvents?.ReportInfo(message);
        return new MissingCloseNotifyException(message);
    }

    // A read of a non-empty buffer that returns 0 without the server's close_notify ends the connection unsafely (ADR-0221).
    private void ThrowWhenEndedWithoutCloseNotify(int read, bool bufferIsEmpty)
    {
        if (read == 0 && !bufferIsEmpty && !CloseNotifyReceived(tlsStream))
        {
            ReportMissingCloseNotifyInOpenSslTrace();
            throw IsOnlyTheFailedSendLeft ? new RequestMetResetException(EndedWithoutCloseNotify()) : EndedWithoutCloseNotify();
        }
    }

    // The Schannel build writes the failure under -v when the transfer fails with it, and the OpenSSL build SSL_write's
    // line at a write after it; the OpenSSL build sends no close_notify on the ended connection (BL-7597).
    private MissingCloseNotifyException EndedWithoutCloseNotify()
    {
        _tlsEnded |= matchesOpenSslBuild;
        _isWriteRefused = matchesOpenSslBuild;
        return new MissingCloseNotifyException(missingCloseNotifyMessage)
        {
            IsEndWithoutCloseNotify = true,
            VerboseLines = matchesOpenSslBuild ? [] : [missingCloseNotifyMessage],
            RefusedSendVerboseLines = matchesOpenSslBuild ? [TlsFailureMessages.OpenSslWriteAfterEndFailure] : [],
        };
    }

    // OpenSSL answers the end with an alert, and curl writes SSL_read's error before its own text for it (measured with
    // curl 8.24.0, STD-497, ADR-1997).
    private void ReportMissingCloseNotifyInOpenSslTrace()
    {
        // The header of the record the alert goes in, which curl shows before the alert.
        TraceEvents?.ReportTlsMessage(new TlsMessageEvent
        {
            ProtocolVersion = TraceWireVersion,
            ContentType = Protocol.Abstractions.TlsContentType.RecordHeader,
            Sent = true,
            Bytes = new byte[] { 21, 3, 3, 0, 2 },
        });
        ReportAlertSentInOpenSslTrace(TlsAlertDescription.DecodeError);
        TraceEvents?.ReportInfo(TlsFailureMessages.OpenSslUnexpectedEofReadFailure);
        TraceEvents?.ReportInfo(missingCloseNotifyMessage);
    }

    // curl's OpenSSL build prints each alert its message callback sees, with the connection's version, on the read that
    // takes it in: the server's close_notify as the read ends at it, a fatal alert as the read fails (STD-401).
    private void ReportAlertReceivedInOpenSslTrace(TlsAlertException alert) =>
        TraceEvents?.ReportTlsMessage(new TlsMessageEvent
        {
            ProtocolVersion = TraceWireVersion,
            ContentType = Protocol.Abstractions.TlsContentType.Alert,
            Sent = false,
            Bytes = new byte[] { alert.IsWarning ? (byte)1 : (byte)2, (byte)alert.Alert },
        });

    // The alert curl's OpenSSL build sends, and prints, for a record it refuses after the handshake (STD-497).
    private void ReportAlertSentInOpenSslTrace(TlsAlertDescription alert) =>
        TraceEvents?.ReportTlsMessage(new TlsMessageEvent
        {
            ProtocolVersion = TraceWireVersion,
            ContentType = Protocol.Abstractions.TlsContentType.Alert,
            Sent = true,
            Bytes = new byte[] { 2, (byte)alert },
        });

    private void ReportCloseNotifyInOpenSslTrace(int read, bool bufferIsEmpty)
    {
        if (TraceEvents is null || read != 0 || bufferIsEmpty || _closeNotifyTraced)
        {
            return;
        }

        _closeNotifyTraced = true;
        TraceEvents.ReportTlsMessage(SessionTicketRecordDetector.CloseNotifyReceived with { ProtocolVersion = TraceWireVersion });
    }

    // The Schannel build takes in the whole of what the socket holds, so the server's close_notify, sent right
    // after the data, is noted by the read that returns the data and written before it (STD-343). The hand-built
    // client reads a record at a time, so when the transport already holds more it takes the next record in now.
    private async ValueTask<bool> TakeInNextRecordWhenTransportHoldsMoreAsync(int read, CancellationToken cancellationToken)
    {
        if (TicketEvents is null || read == 0 || !await TransportHoldsMoreAsync().ConfigureAwait(false))
        {
            return false;
        }

        try
        {
            await (tlsStream is Tls13ClientStream tls13 ? tls13.ReadAheadAsync(cancellationToken) : ((Tls12ClientStream)tlsStream).ReadAheadAsync(cancellationToken)).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            // The caller still gets the data this read has; the next read goes on with the record (BL-7336).
            return false;
        }
    }

    // Written after the tickets the same read took in, so the close line follows the renegotiation blocks and
    // sits just before the response head, as the Schannel build writes it (STD-343).
    private void ReportCloseNotifyTakenInAhead(bool tookInNextRecord)
    {
        if (tookInNextRecord && CloseNotifyReceived(tlsStream))
        {
            _closeNotifyReported = true;
            TicketEvents!.ReportTlsMessage(SessionTicketRecordDetector.CloseNotifyReceived);
        }
    }

    // The Schannel build's three lines for the server's close_notify, once, at the read that ends at it
    // (measured with curl 8.23.0 against openssl s_server -www, STD-343). The hand-built client takes the
    // alert in a read of its own, after the data, so the close line comes just before the shutdown line.
    private void ReportShutdownAtCloseNotify(int read, bool bufferIsEmpty)
    {
        if (TicketEvents is null || read != 0 || bufferIsEmpty || _shutdownReported || !CloseNotifyReceived(tlsStream))
        {
            return;
        }

        _shutdownReported = true;
        if (!_closeNotifyReported)
        {
            _closeNotifyReported = true;
            TicketEvents.ReportTlsMessage(SessionTicketRecordDetector.CloseNotifyReceived);
        }

        TicketEvents.ReportInfo("schannel: server indicated shutdown in a prior call");
        TicketEvents.ReportDataReceived([]);
    }

    // The client stream takes each ticket in the clear, one per record from the servers curl
    // meets, so each ticket received since the last read is reported as one ticket record. A certificate request is reported
    // as one too: curl's Schannel build calls every message after the handshake a renegotiation (BL-7586).
    private void ReportNewTickets()
    {
        if (TicketEvents is null || tlsStream is not Tls13ClientStream tls13)
        {
            return;
        }

        for (; _postHandshakeMessagesReported < tls13.Handshake.ReceivedTicketCount + tls13.Handshake.PostHandshakeCertificateRequestCount; _postHandshakeMessagesReported++)
        {
            TicketEvents.ReportTlsMessage(TicketMessage);
        }
    }

    private const int Tls13WireVersion = 0x0304;

    private bool _isWriteUnfinished;

    // OpenSSL writes nothing more on a connection that ended without close_notify (BL-7597).
    private bool _isWriteRefused;

    public async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_isWriteRefused)
        {
            throw new IOException(TlsFailureMessages.OpenSslWriteAfterEndFailure);
        }

        _isWriteUnfinished = true;
        _sentAnything = true;
        try
        {
            await tlsStream.WriteAsync(buffer, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException failure) when (CurlSocketErrorText.SendFailure(failure) is not null)
        {
            _requestMetReset = MayBeRefusedOverTls12;
            throw;
        }

        _isWriteUnfinished = false;
    }

    public ValueTask FlushAsync(CancellationToken cancellationToken) =>
        new(tlsStream.FlushAsync(cancellationToken));

    /// <inheritdoc />
    public async ValueTask<IConnection?> ClearTlsAsync(bool sendCloseNotifyFirst, CancellationToken cancellationToken)
    {
        _tlsEnded = true;
        try
        {
            if (sendCloseNotifyFirst || !matchesOpenSslBuild)
            {
                await ShutdownAsync(tlsStream, cancellationToken).ConfigureAwait(false);
            }

            return await ReadsCloseNotifyAsync(cancellationToken).ConfigureAwait(false) ? PlaintextAfterTls() : null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    // A read-ahead may already have taken the server's plain-text reply (STD-429).
    private IConnection PlaintextAfterTls() =>
        ReadAheadTransport is { HasReadAheadBytes: true } transport ? new ReadAheadServedConnection(plaintext, transport) : plaintext;

    /// <inheritdoc />
    /// <remarks>Sends <c>close_notify</c>, then ends the TCP send side under it.</remarks>
    public async ValueTask ShutDownSendingAsync(CancellationToken cancellationToken)
    {
        _tlsEnded = true;
        await ShutdownAsync(tlsStream, cancellationToken).ConfigureAwait(false);
        await plaintext.ShutDownSendingAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <remarks>
    /// Sends <c>close_notify</c> first, as curl's OpenSSL and Schannel builds both do (BL-3987,
    /// ADR-0959), unless <see cref="ClearTlsAsync" /> or <see cref="ShutDownSendingAsync" /> already ended TLS.
    /// </remarks>
    public async ValueTask DisposeAsync()
    {
        await SendCloseNotifyAsync().ConfigureAwait(false);
        try
        {
            await tlsStream.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
            // The transport is closed below whatever the TLS stream's own disposal throws.
        }

        await plaintext.DisposeAsync().ConfigureAwait(false);
        clientCertificate?.Dispose();
    }

    /// <summary>Gets how long disposing waits for <c>close_notify</c> to be sent before it gives up, as curl's non-blocking <c>SSL_shutdown</c> does.</summary>
    internal TimeSpan CloseNotifyTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Gets the clock <see cref="CloseNotifyTimeout" /> runs on.</summary>
    internal TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    private async ValueTask SendCloseNotifyAsync()
    {
        // close_notify could only follow part of a record, or wait behind it (BL-7156).
        if (_tlsEnded || _isWriteUnfinished)
        {
            return;
        }

        _tlsEnded = true;
        try
        {
            using CancellationTokenSource timeout = new(CloseNotifyTimeout, TimeProvider);
            await ShutdownAsync(tlsStream, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // The transfer is over either way; curl ignores a close_notify it cannot send too.
        }
    }

    // The server's close_notify reads as 0 and is recorded; data, or a bare end, is not. The
    // record layers read the transport a record at a time, so nothing after close_notify is lost.
    private async ValueTask<bool> ReadsCloseNotifyAsync(CancellationToken cancellationToken) =>
        await tlsStream.ReadAsync(new byte[1], cancellationToken).ConfigureAwait(false) == 0 && CloseNotifyReceived(tlsStream);

    // A stream that is neither hand-built client (a test's plain stream) has no TLS to end.
    private static Task ShutdownAsync(Stream tlsStream, CancellationToken cancellationToken) => tlsStream switch
    {
        Tls13ClientStream tls13 => tls13.ShutdownAsync(cancellationToken),
        Tls12ClientStream tls12 => tls12.ShutdownAsync(cancellationToken),
        _ => Task.CompletedTask,
    };

    private static bool CloseNotifyReceived(Stream tlsStream) =>
        tlsStream is Tls13ClientStream tls13 ? tls13.CloseNotifyReceived : tlsStream is Tls12ClientStream { CloseNotifyReceived: true };
}
