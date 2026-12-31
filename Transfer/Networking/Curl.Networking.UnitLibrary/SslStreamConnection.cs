using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The secure <see cref="IConnection" /> <see cref="SslStreamTlsProvider" /> returns: reads
/// and writes go through the authenticated <see cref="SslStream" />, which runs over the
/// plaintext connection this one owns, as it owns the client certificate presented.
/// A read returns 0 at the server's <c>close_notify</c>, and fails with
/// <see cref="MissingCloseNotifyException" /> when the connection ends without one, as every
/// curl build fails it (ADR-0221). <see cref="SslStream" /> returns 0 for both, so the
/// transport under it says which: only a bare end reads the transport to its end.
/// </summary>
/// <param name="sslStream">The authenticated stream, left open on its inner stream.</param>
/// <param name="transport">The stream <paramref name="sslStream" /> runs over.</param>
/// <param name="plaintext">The connection underneath, disposed with this one.</param>
/// <param name="clientCertificate">
/// The <c>--cert</c> certificate presented, disposed with this one so a key the platform
/// stored for it is removed; <see langword="null" /> when none was.
/// </param>
/// <param name="missingCloseNotifyMessage">The message a read fails with when <c>close_notify</c> never came.</param>
/// <param name="matchesOpenSslBuild">
/// Whether <see cref="ClearTlsAsync" /> clears TLS as curl's OpenSSL build does, sending
/// <c>close_notify</c> first only when asked, or, <see langword="false" />, as curl 8.22.0's
/// Schannel build does, always sending it first and writing its <c>schannel:</c> lines (ADR-1261).
/// </param>
internal sealed class SslStreamConnection(
    SslStream sslStream,
    ConnectionStream transport,
    IConnection plaintext,
    X509Certificate2? clientCertificate,
    string missingCloseNotifyMessage,
    bool matchesOpenSslBuild) : IConnection
{
    /// <summary>The Schannel build's line once the server's <c>close_notify</c> has cleared TLS.</summary>
    internal const string SchannelCloseNotifyReceivedLine = "schannel: server close notification received (close_notify)";

    /// <summary>Gets the host name the handshake verified, which the Schannel build's shutting-down line names.</summary>
    internal string PeerHostName { get; init; } = string.Empty;

    /// <summary>
    /// Gets the Schannel build's line as it shuts TLS down for <c>CCC</c>, naming the host and the
    /// server's port (0 when the connection has no IP end point).
    /// </summary>
    /// <param name="hostName">The host name the handshake verified.</param>
    /// <param name="remoteEndPoint">The connection's remote end point.</param>
    /// <returns>The line.</returns>
    internal static string SchannelShutdownLine(string hostName, EndPoint? remoteEndPoint) =>
        $"schannel: shutting down SSL/TLS connection with {hostName} port {(remoteEndPoint as IPEndPoint)?.Port ?? 0}";

    // Set once close_notify has been sent or TLS cleared, so disposing sends no second one.
    private bool _tlsEnded;

    /// <summary>Gets whether the curl build being matched is the Schannel one, which words a read cut by an alert its own way.</summary>
    internal bool MatchesSchannelBuild { get; init; }

    /// <summary>Whether the server asked for a client certificate during the handshake (STD-192).</summary>
    internal Func<bool> ServerRequestedClientCertificate { get; init; } = static () => false;

    /// <summary>Whether the server certificate is verified, that is, not <c>--insecure</c>; the Schannel build words a read cut by an alert differently then (STD-253).</summary>
    internal bool PeerVerified { get; init; }

    private bool _plaintextReceived;

    private bool CertificateRequestedBeforeAnyPlaintext => ServerRequestedClientCertificate() && !_plaintextReceived;

    // A stream that never authenticated has no protocol to ask for.
    private bool IsTls12 => sslStream.IsAuthenticated && sslStream.SslProtocol == SslProtocols.Tls12;

    /// <summary>Gets the clock <see cref="AlertResetWait" /> is measured on.</summary>
    internal TimeProvider Clock { get; init; } = TimeProvider.System;

    /// <summary>
    /// How long a read that decrypted a refusal alert waits to see the connection reset (STD-253, BL-6494). curl verifies
    /// the server between the handshake and its request, about 15 ms, and loses the alert only to a reset it has met by
    /// then; a later one leaves it the alert (BL-7607, ADR-1558; measured, curl 8.24.0).
    /// </summary>
    internal static readonly TimeSpan AlertResetWait = TimeSpan.FromMilliseconds(10);

    // The read text of an alert: verifying the server, curl 8.23.0's Schannel build reads after a reset that
    // follows the alert has discarded it, and prints the aborted receive (STD-253, BL-6494; measured).
    // The Schannel build's failf writes the text under -v as well (STD-441).
    private async ValueTask<string> AlertReadFailureTextAsync(IOException failure, CancellationToken cancellationToken)
    {
        var text = await AlertIsLostToAResetAsync(failure, cancellationToken).ConfigureAwait(false)
            ? TlsFailureMessages.SchannelAbortedReadFailure
            : TlsFailureMessages.AlertReadFailure(failure, MatchesSchannelBuild, clientCertificate is not null, CertificateRequestedBeforeAnyPlaintext, IsTls12)!;
        text = TlsFailureMessages.SchannelReceiveTextAfter(text, _sentAnything);
        if (MatchesSchannelBuild && !TlsFailureMessages.IsReceiveFailure(text))
        {
            TicketEvents.ReportInfo(text);
        }

        return text;
    }

    private async ValueTask<bool> AlertIsLostToAResetAsync(IOException failure, CancellationToken cancellationToken)
    {
        if (!TlsFailureMessages.AlertIsLostToAFollowingReset(failure, MatchesSchannelBuild, plaintext.IsSecure, CertificateRequestedBeforeAnyPlaintext, PeerVerified || (IsTls12 && _sentAnything)))
        {
            return false;
        }

        // Under -k curl reads as soon as its request is sent, so over TLS 1.2 it loses the alert only to a reset the request
        // has met by then, as from a server that closes with its alert; a later reset leaves it (BL-7601; measured, curl 8.24.0).
        // With nothing to send, as imaps before its greeting, curl is waiting when the alert comes and reads it (BL-7631).
        return PeerVerified
            ? await transport.EndsInResetAsync(AlertResetWait, Clock, cancellationToken).ConfigureAwait(false)
            : await transport.HasReadAheadMetResetAsync(cancellationToken).ConfigureAwait(false);
    }

    // The handler that reports the failed read writes an aborted receive's text under -v itself, then these lines (BL-7601).
    internal static MissingCloseNotifyException AlertReadFailureOf(string text, IOException? readFailure = null) =>
        new(text) { VerboseLines = TlsFailureMessages.IsReceiveFailure(text) ? SchannelReceiveErrorLines : [], ReadFailure = readFailure };

    // A socket error before any plaintext, with a read posted since the handshake as curl's Schannel build has one under
    // -k, is that read's: curl ends with the failed receive even where its request met the reset too, exit 56 (BL-7416;
    // measured, curl 8.24.0). As a MissingCloseNotifyException it is what a failed send reports in its place.
    private string? MetByTheReadAhead(IOException failure) =>
        transport.HasReadAheadBytes && !_plaintextReceived ? CurlSocketErrorText.ReceiveFailure(failure, MatchesSchannelBuild) : null;

    // Inside a proxy's TLS tunnel curl was not measured (ADR-1991), so AlertReadFailure words the failure there, exit 56.
    private string? HandshakeMessageReadFailure(IOException failure) =>
        MatchesSchannelBuild && !plaintext.IsSecure ? TlsFailureMessages.SchannelHandshakeMessageReadFailure(failure) : null;

    private static MissingCloseNotifyException RefusedHandshakeMessage(string text) =>
        TransferTlsRefusal.Note(new MissingCloseNotifyException(text) { ExitCode = CurlExitCode.SslConnectError });

    /// <summary>
    /// Gets the detector that tells, at the first read returning plaintext, how many session
    /// ticket records came before it; <see langword="null" /> when none is watching (BL-1089).
    /// </summary>
    internal SessionTicketRecordDetector? TicketRecords { get; init; }

    /// <summary>
    /// Gets where each session ticket record <see cref="TicketRecords" /> counts is reported, as
    /// a received <c>NewSessionTicket</c> <see cref="TlsMessageEvent" />, the handshake's events;
    /// the Schannel build's <c>CCC</c> lines are reported there too.
    /// </summary>
    internal ITransferEvents TicketEvents { get; init; } = NoTransferEvents.Instance;

    /// <summary>Gets <see langword="true" />: traffic is encrypted.</summary>
    public bool IsSecure => true;

    /// <summary>Gets the plaintext connection's remote endpoint.</summary>
    public EndPoint? RemoteEndPoint => plaintext.RemoteEndPoint;

    /// <summary>Gets the plaintext connection's local endpoint.</summary>
    public EndPoint? LocalEndPoint => plaintext.LocalEndPoint;

    /// <summary>Gets the plaintext connection's socket handle.</summary>
    public nint? SocketHandle => plaintext.SocketHandle;

    /// <inheritdoc />
    public TlsSessionPeer? TlsSessionPeer => plaintext.TlsSessionPeer;

    /// <summary>Asks the plaintext connection TLS runs over whether the peer has closed it.</summary>
    public bool HasPeerClosed => plaintext.HasPeerClosed;

    /// <summary>Asks the plaintext connection TLS runs over whether bytes are waiting on it.</summary>
    public bool HasInputPending => plaintext.HasInputPending;

    /// <inheritdoc />
    /// <exception cref="MissingCloseNotifyException">
    /// The connection ended without <c>close_notify</c>, at a record boundary (where
    /// <see cref="SslStream" /> returns 0) or inside a record (where it throws); or the server's alert, or a malformed handshake
    /// message, which is exit 35 in the Schannel build, ended the read.
    /// </exception>
    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        int read;
        try
        {
            read = await ReadRecordsAsync(buffer, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException failure) when (_requestMetReset && CertificateRequestedBeforeAnyPlaintext)
        {
            throw new RequestMetResetException(failure);
        }
        catch (IOException) when (transport.TransportEnded)
        {
            throw EndedWithoutCloseNotify();
        }
        catch (IOException failure) when (HandshakeMessageReadFailure(failure) is { } text)
        {
            TicketEvents.ReportInfo(text);
            throw RefusedHandshakeMessage(text);
        }
        catch (IOException failure) when (
            TlsFailureMessages.AlertReadFailure(failure, MatchesSchannelBuild, clientCertificate is not null, CertificateRequestedBeforeAnyPlaintext) is not null)
        {
            // MissingCloseNotifyException is the exception whose message the HTTP handler prints as it stands.
            throw AlertReadFailureOf(await AlertReadFailureTextAsync(failure, cancellationToken).ConfigureAwait(false), failure);
        }
        catch (IOException failure) when (MetByTheReadAhead(failure) is { } received)
        {
            throw new MissingCloseNotifyException(received) { VerboseLines = SchannelReceiveErrorLines, ReadFailure = failure };
        }
        catch (IOException failure) when (MatchesSchannelBuild && CurlSocketErrorText.ReceiveFailure(failure, isWindows: true) is not null)
        {
            throw new TlsReceiveResetException(failure, SchannelReceiveErrorLines);
        }

        ThrowIfEndedWithoutCloseNotify(read, buffer.IsEmpty);
        _plaintextReceived |= read > 0;
        await ObserveUnreadTransportBytesBeforeFirstPlaintextAsync(read).ConfigureAwait(false);
        TicketRecords?.ReportTicketRecords(read, TicketEvents);
        ReportShutdownAfterCloseNotify(read, buffer.IsEmpty, TicketRecords, TicketEvents);
        TicketRecords?.ReportCloseNotifyAlert(TicketEvents);
        return read;
    }

    private void ThrowIfEndedWithoutCloseNotify(int read, bool bufferIsEmpty)
    {
        if (read == 0 && !bufferIsEmpty && transport.TransportEnded)
        {
            throw EndedWithoutCloseNotify();
        }
    }

    // What curl 8.24.0's Schannel build writes under -v after a receive the socket failed (measured, BL-7597).
    internal static readonly string[] SchannelReceiveErrorLines = ["schannel: recv returned error 56"];

    // curl's Schannel build writes this failure under -v too, when the transfer fails with it (measured, BL-7597).
    private MissingCloseNotifyException EndedWithoutCloseNotify() =>
        new(missingCloseNotifyMessage)
        {
            IsEndWithoutCloseNotify = true,
            VerboseLines = MatchesSchannelBuild ? [missingCloseNotifyMessage] : [],
        };

    // What a record after the last plaintext returned failed with; every later read fails with it.
    private ExceptionDispatchInfo? _failureAfterPlaintext;

    // Reads one record's plaintext, then that of each whole record received with it. SslStream would do so itself, but
    // drops what it has decrypted when a later record fails, where curl writes it and then exits 56 (STD-530, ADR-1719).
    private async ValueTask<int> ReadRecordsAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        _failureAfterPlaintext?.Throw();
        transport.EndsReadsAtRecordEnds = true;
        var read = await sslStream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        return read == 0 ? 0 : read + await ReadHeldRecordsAsync(buffer[read..], cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<int> ReadHeldRecordsAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        var total = 0;
        transport.ReadsHeldBytesOnly = true;
        try
        {
            for (var read = 1; read > 0 && total < buffer.Length && transport.HoldsWholeApplicationDataRecord; total += read)
            {
                read = await sslStream.ReadAsync(buffer[total..], cancellationToken).ConfigureAwait(false);
            }
        }
        catch (NoHeldBytesException)
        {
            // The held records left carry no plaintext, as a TLS 1.3 session ticket does; the next read waits for more.
        }
        catch (IOException failure)
        {
            _failureAfterPlaintext = ExceptionDispatchInfo.Capture(failure);
            if (HandshakeMessageReadFailure(failure) is { } text)
            {
                // SslStream fails every send from here on, and a protocol that sends next never comes to the read that names it.
                RefusedHandshakeMessage(text);
            }
        }
        finally
        {
            transport.ReadsHeldBytesOnly = false;
        }

        return total;
    }

    /// <summary>
    /// Gets the check run at the first read returning plaintext: the bytes, at most <see cref="UnreadTransportBytesPeeked" />,
    /// the plain socket under the connection holds that nobody has read, left there. By default it peeks the socket.
    /// </summary>
    internal Func<IConnection, ReadOnlyMemory<byte>> PeekUnreadTransportBytes { get; init; } = SocketPeekUnreadBytes;

    /// <summary>The most unread bytes <see cref="PeekUnreadTransportBytes" /> looks at: more than a TLS 1.3 alert record.</summary>
    internal const int UnreadTransportBytesPeeked = 64;

    /// <summary>Peeks at the bytes the socket under a plain connection holds that nobody has read, leaving them there.</summary>
    /// <param name="connection">The connection the TLS runs over.</param>
    /// <returns>Up to <see cref="UnreadTransportBytesPeeked" /> bytes; none when the connection is not a plain socket or holds none.</returns>
    [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
    internal static ReadOnlyMemory<byte> SocketPeekUnreadBytes(IConnection connection)
    {
        if (connection.IsSecure || connection.SocketHandle is not { } handle)
        {
            return ReadOnlyMemory<byte>.Empty;
        }

        try
        {
            using Socket socket = new(new SafeSocketHandle(handle, ownsHandle: false));
            var waiting = new byte[Math.Min(socket.Available, UnreadTransportBytesPeeked)];
            return waiting.Length == 0 ? ReadOnlyMemory<byte>.Empty : waiting.AsMemory(0, socket.Receive(waiting, SocketFlags.Peek));
        }
        catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
        {
            return ReadOnlyMemory<byte>.Empty;
        }
    }

    // curl's Schannel build takes in all the socket holds, so a close_notify the server sent right after the data
    // is noted by the read that returns the data, and written before it (STD-343, measured with -k). SslStream can
    // stop at the data's last record, so the bytes still on the socket are shown to the detector, unread, before it
    // counts the first read that returns plaintext. A read-ahead has taken them off the socket, so it is asked instead.
    private async ValueTask ObserveUnreadTransportBytesBeforeFirstPlaintextAsync(int read)
    {
        if (read == 0 || TicketRecords is not { CountsTicketsAtFirstPlaintext: true } records)
        {
            return;
        }

        var unread = transport.HasReadAheadBytes
            ? await transport.PeekReadAheadBytesAsync(UnreadTransportBytesPeeked).ConfigureAwait(false)
            : PeekUnreadTransportBytes(plaintext);
        records.ObserveReceived(unread.Span);
    }

    /// <summary>
    /// Reports, for a read that returned 0 at <c>close_notify</c> while <paramref name="ticketRecords" /> is
    /// watching, curl's Schannel build's close notification line unless it came before, then its
    /// <c>server indicated shutdown in a prior call</c> line and the 0 bytes it passes on
    /// (measured with curl 8.22.0 against <c>openssl s_server -WWW</c>, BL-4067; with curl 8.23.0 on TLS 1.2, STD-343).
    /// </summary>
    /// <param name="read">The bytes the read returned.</param>
    /// <param name="bufferIsEmpty">Whether the read asked for no bytes.</param>
    /// <param name="ticketRecords">The detector watching the records, or <see langword="null" />.</param>
    /// <param name="events">Where the line and the 0 bytes are reported.</param>
    internal static void ReportShutdownAfterCloseNotify(int read, bool bufferIsEmpty, SessionTicketRecordDetector? ticketRecords, ITransferEvents events)
    {
        if (read == 0 && !bufferIsEmpty && ticketRecords is not null)
        {
            ticketRecords.ReportCloseNotifyOnce(events);
            events.ReportInfo("schannel: server indicated shutdown in a prior call");
            events.ReportDataReceived([]);
        }
    }

    private bool _isWriteUnfinished;

    // Whether anything was written, which decides how a refused handshake's lost receive is worded (BL-7631).
    private bool _sentAnything;

    // Verifying the server, curl's Schannel build ends with the send that met the reset of a server that refused the client
    // certificate, exit 55, and reads nothing after it, so a read made for the reason of a failed write gives none (BL-7607).
    private bool _requestMetReset;

    /// <inheritdoc />
    /// <remarks>
    /// A cancelled write returns at once, whatever <see cref="SslStream" /> does with the token: it waits without one
    /// while it answers a TLS 1.3 post-handshake message, and <c>-m</c> must end that wait too (BL-7156, ADR-1807).
    /// </remarks>
    public async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _isWriteUnfinished = true;
        _sentAnything = true;
        try
        {
            await sslStream.WriteAsync(buffer, cancellationToken).AsTask().WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException failure) when (CurlSocketErrorText.SendFailure(failure) is not null)
        {
            _requestMetReset = MatchesSchannelBuild && PeerVerified;
            throw;
        }

        _isWriteUnfinished = false;
    }

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) =>
        new(sslStream.FlushAsync(cancellationToken));

    /// <inheritdoc />
    /// <remarks>
    /// Measured with <c>--ftp-ssl-ccc</c> (BL-636): curl's OpenSSL build sends
    /// <c>close_notify</c> first only in active mode, and in either mode goes on in plain text
    /// once the server's has arrived; curl 8.22.0's Schannel build writes its shutting-down line,
    /// sends <c>close_notify</c> in either mode, and goes on in plain text once the server's has
    /// arrived, writing its close-notification line (BL-4910, ADR-1261). Data or an end in place
    /// of the server's <c>close_notify</c> fails it in both builds.
    /// </remarks>
    public async ValueTask<IConnection?> ClearTlsAsync(bool sendCloseNotifyFirst, CancellationToken cancellationToken)
    {
        _tlsEnded = true;
        try
        {
            if (!matchesOpenSslBuild)
            {
                TicketEvents.ReportInfo(SchannelShutdownLine(PeerHostName, plaintext.RemoteEndPoint));
            }

            if (sendCloseNotifyFirst || !matchesOpenSslBuild)
            {
                await sslStream.ShutdownAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            if (!await ReadsCloseNotifyAsync(cancellationToken).ConfigureAwait(false))
            {
                return null;
            }

            if (!matchesOpenSslBuild)
            {
                TicketEvents.ReportInfo(SchannelCloseNotifyReceivedLine);
            }

            return transport.MayHavePlaintextBeforeConnection ? new ReadAheadServedConnection(plaintext, transport) : plaintext;
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    /// <remarks>Sends <c>close_notify</c>, then ends the TCP send side under it.</remarks>
    public async ValueTask ShutDownSendingAsync(CancellationToken cancellationToken)
    {
        _tlsEnded = true;
        await sslStream.ShutdownAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
        await plaintext.ShutDownSendingAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Sends <c>close_notify</c> first, as curl 8.18.0's OpenSSL build and curl 8.22.0's Schannel
    /// build both do when they close a connection (BL-3984, ADR-0959), unless TLS has already
    /// ended, the server has closed the transport or a write was left unfinished, which <c>close_notify</c> could only
    /// follow part of a record or wait behind (BL-7156); a failure to send it is ignored, as curl's is.
    /// </remarks>
    public async ValueTask DisposeAsync()
    {
        await SendCloseNotifyAsync().ConfigureAwait(false);
        try
        {
            await sslStream.DisposeAsync().ConfigureAwait(false);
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
        if (_tlsEnded || _isWriteUnfinished || transport.TransportEnded)
        {
            return;
        }

        _tlsEnded = true;
        try
        {
            using CancellationTokenSource timeout = new(CloseNotifyTimeout, TimeProvider);
            await sslStream.ShutdownAsync().WaitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // The transfer is over either way; curl ignores a close_notify it cannot send too.
        }
    }

    // The server's close_notify reads as 0 with the transport still open; data or a bare end does not.
    private async ValueTask<bool> ReadsCloseNotifyAsync(CancellationToken cancellationToken) =>
        await sslStream.ReadAsync(new byte[1], cancellationToken).ConfigureAwait(false) == 0 && !transport.TransportEnded;
}
