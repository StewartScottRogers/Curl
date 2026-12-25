using System.Buffers.Binary;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Tells, from the TLS records <see cref="System.Net.Security.SslStream" /> reads under it,
/// how many records the server sent after a TLS 1.3 handshake and before the first
/// application data that carried no application data: the <c>NewSessionTicket</c> records,
/// each of which curl 8.21.0's Schannel build answers with its three <c>schannel:</c>
/// renegotiation lines (BL-1089, ADR-0309).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="System.Net.Security.SslStream" /> decrypts a ticket out of sight, so the records
/// are told apart by size. Every TLS 1.3 record carries its plaintext, one inner content type
/// byte and a 16-byte AEAD tag, so an application data record yields its length less 17
/// bytes of plaintext (servers do not pad), a ticket record none. The first read that returns
/// plaintext returns the plaintext of consecutive records, so the ticket records are the
/// fewest leading records after which a run of records accounts for exactly the bytes read.
/// A read that stops inside a record matches no run, and so counts no ticket.
/// </para>
/// <para>
/// It looks only until that first read: a ticket that arrives later goes unreported.
/// </para>
/// </remarks>
internal sealed class SessionTicketRecordDetector
{
    private const int RecordHeaderLength = 5;

    private const int Tls13RecordOverhead = 17;

    private const int CloseNotifyPlaintextLength = 2;

    /// <summary>
    /// Gets the event a received ticket record is reported as: a TLS 1.3 <c>NewSessionTicket</c>,
    /// of which only the handshake type is given, as curl's Schannel build words no more of it.
    /// </summary>
    internal static readonly TlsMessageEvent NewSessionTicketReceived = new()
    {
        ProtocolVersion = 0x0304,
        ContentType = TlsContentType.Handshake,
        Sent = false,
        Bytes = new byte[] { 4 },
    };

    /// <summary>Gets the event the server's received <c>close_notify</c> alert is reported as.</summary>
    internal static readonly TlsMessageEvent CloseNotifyReceived = new()
    {
        ProtocolVersion = 0x0304,
        ContentType = TlsContentType.Alert,
        Sent = false,
        Bytes = new byte[] { 1, 0 },
    };

    private readonly byte[] _header = new byte[RecordHeaderLength];

    private readonly List<int> _plaintextLengths = [];

    private int _headerBytesRead;

    private int _bodyBytesLeft;

    private bool _handshakeComplete;

    private bool _finished;

    private const byte AlertRecordType = 21;

    private bool _watchesAlertRecordsOnly;

    private bool _inAlertRecord;

    private bool _alertRecordComplete;

    /// <summary>
    /// Makes the detector watch a TLS 1.2 connection, whose alerts keep their record type in the clear
    /// and which carries no session tickets: only a complete alert record after the handshake is noted,
    /// and <see cref="ReportCloseNotifyAlert" /> reports it (STD-343).
    /// </summary>
    public void WatchAlertRecordsOnly() => _watchesAlertRecordsOnly = true;

    /// <summary>
    /// Gets whether the detector watches TLS 1.3 tickets and has not yet counted them at the first read returning
    /// plaintext: bytes shown to it now are taken as following every record already shown.
    /// </summary>
    public bool CountsTicketsAtFirstPlaintext => !_finished && !_watchesAlertRecordsOnly;

    /// <summary>
    /// Reports the server's <c>close_notify</c> once, as a received alert, when a watch of alert records only
    /// has seen a whole alert record after the handshake: the read that took it in carries the line before its
    /// data, as curl's Schannel build prints it (STD-343). Nothing is reported by a detector that watches tickets.
    /// </summary>
    /// <param name="events">Where the alert is reported.</param>
    public void ReportCloseNotifyAlert(ITransferEvents events)
    {
        if (_alertRecordComplete)
        {
            ReportCloseNotifyOnce(events);
        }
    }

    /// <summary>
    /// Reports the server's <c>close_notify</c> as a received alert unless it has been reported already: for a read that
    /// returned 0 at it, which has had it received by then whether or not the records showed it (STD-343).
    /// </summary>
    /// <param name="events">Where the alert is reported.</param>
    public void ReportCloseNotifyOnce(ITransferEvents events)
    {
        if (!CloseNotifyFollows)
        {
            CloseNotifyFollows = true;
            events.ReportTlsMessage(CloseNotifyReceived);
        }
    }

    /// <summary>
    /// Follows the record boundaries in <paramref name="received" />, the next bytes read from
    /// the transport, queuing each record that completes after <see cref="MarkHandshakeComplete" />.
    /// </summary>
    /// <param name="received">The bytes, in the order read.</param>
    public void ObserveReceived(ReadOnlySpan<byte> received)
    {
        while (!_finished && !received.IsEmpty)
        {
            received = _bodyBytesLeft > 0 ? SkipBody(received) : ReadHeader(received);
        }
    }

    /// <summary>
    /// Marks the handshake complete: records already received belong to it and are forgotten,
    /// and every record that completes from now on is queued.
    /// </summary>
    public void MarkHandshakeComplete()
    {
        _plaintextLengths.Clear();
        _handshakeComplete = true;
    }

    /// <summary>
    /// Returns how many of the queued records were ticket records, given the first read after
    /// the handshake that returned plaintext; after it, nothing more is observed.
    /// </summary>
    /// <param name="plaintextRead">The bytes of plaintext the read returned; 0 counts nothing.</param>
    /// <returns>The number of ticket records, 0 when no run of records accounts for the read.</returns>
    public int CountTicketRecords(int plaintextRead)
    {
        if (_finished || plaintextRead == 0)
        {
            return 0;
        }

        _finished = true;
        for (int tickets = 0; tickets < _plaintextLengths.Count; tickets++)
        {
            if (RunEndAccountingFor(tickets, plaintextRead) is int end and >= 0)
            {
                CloseNotifyFollows = ClosesWithCloseNotify(end);
                return tickets;
            }
        }

        return 0;
    }

    /// <summary>
    /// Gets the event a received <c>NewSessionTicket</c> is reported as; by default
    /// <see cref="NewSessionTicketReceived" />, which names no renegotiated handshake.
    /// </summary>
    public TlsMessageEvent TicketMessage { get; set; } = NewSessionTicketReceived;

    /// <summary>
    /// Gets whether <see cref="CountTicketRecords" /> found the server's <c>close_notify</c>
    /// already received after the records the read returned: one last complete record of
    /// two bytes of plaintext, the alert's level and description (BL-4067).
    /// </summary>
    public bool CloseNotifyFollows { get; private set; }

    /// <summary>
    /// Reports each ticket record <see cref="CountTicketRecords" /> finds to
    /// <paramref name="events" /> as a received <c>NewSessionTicket</c>, of which only the
    /// handshake type is known: <see cref="System.Net.Security.SslStream" /> decrypted it out of sight.
    /// </summary>
    /// <param name="plaintextRead">The bytes of plaintext the read returned.</param>
    /// <param name="events">Where the tickets are reported.</param>
    public void ReportTicketRecords(int plaintextRead, ITransferEvents events)
    {
        if (_watchesAlertRecordsOnly)
        {
            return;
        }

        bool counted = !_finished && plaintextRead != 0;
        for (int ticketRecords = CountTicketRecords(plaintextRead); ticketRecords > 0; ticketRecords--)
        {
            events.ReportTlsMessage(TicketMessage);
        }

        if (counted && CloseNotifyFollows)
        {
            events.ReportTlsMessage(CloseNotifyReceived);
        }
    }

    // The index after the run of records from first whose plaintext is exactly the read, or -1.
    // A run holds at least its first record, so first must name a queued record: asking past
    // the queue is a fault, not a run that accounts for nothing (BL-4771).
    private int RunEndAccountingFor(int first, int plaintextRead)
    {
        int plaintext = _plaintextLengths[first];
        int index = first + 1;
        for (; index < _plaintextLengths.Count && plaintext < plaintextRead; index++)
        {
            plaintext += _plaintextLengths[index];
        }

        return plaintext == plaintextRead ? index : -1;
    }

    private bool ClosesWithCloseNotify(int next) =>
        next == _plaintextLengths.Count - 1 && _plaintextLengths[next] == CloseNotifyPlaintextLength &&
        _bodyBytesLeft == 0 && _headerBytesRead == 0;

    private ReadOnlySpan<byte> SkipBody(ReadOnlySpan<byte> received)
    {
        int skipped = Math.Min(_bodyBytesLeft, received.Length);
        _bodyBytesLeft -= skipped;
        _alertRecordComplete |= _inAlertRecord && _bodyBytesLeft == 0;
        return received[skipped..];
    }

    private ReadOnlySpan<byte> ReadHeader(ReadOnlySpan<byte> received)
    {
        int copied = Math.Min(RecordHeaderLength - _headerBytesRead, received.Length);
        received[..copied].CopyTo(_header.AsSpan(_headerBytesRead));
        _headerBytesRead += copied;
        if (_headerBytesRead == RecordHeaderLength)
        {
            _headerBytesRead = 0;
            _bodyBytesLeft = BinaryPrimitives.ReadUInt16BigEndian(_header.AsSpan(3));
            _inAlertRecord = _watchesAlertRecordsOnly && _handshakeComplete && _header[0] == AlertRecordType;
            QueueRecordIfAfterHandshake(_bodyBytesLeft);
        }

        return received[copied..];
    }

    // A record is queued at its header: SslStream decrypts it only once it has all of it, by
    // which time the queue is read no earlier than the plaintext it yields.
    private void QueueRecordIfAfterHandshake(int recordLength)
    {
        if (_handshakeComplete && !_watchesAlertRecordsOnly)
        {
            _plaintextLengths.Add(Math.Max(0, recordLength - Tls13RecordOverhead));
        }
    }
}
