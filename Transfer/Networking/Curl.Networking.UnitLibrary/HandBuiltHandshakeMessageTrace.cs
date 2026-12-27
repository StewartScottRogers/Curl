using System.Collections.Frozen;
using System.Security.Authentication;

using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Turns what a hand-built handshake's <see cref="TlsHandshakeMessageObserver" /> is told into
/// the OpenSSL build's <see cref="TlsMessageEvent" />s, which <c>-v</c> words as OpenSSL's
/// message callback trace (ADR-0983, BL-4009). OpenSSL's callback carries the connection's
/// version, not the record's: the highest version offered up to and with the server's first
/// handshake message, its ServerHello, and the negotiated one after it (BL-7319), so an alert before that has the offered one (STD-497). That version is known only once the
/// handshake ends, so the messages are held until <see cref="ReportHeld" />, and every message
/// after it, such as a TLS 1.3 <c>NewSessionTicket</c>, is reported as it comes.
/// </summary>
/// <remarks>
/// curl's OpenSSL build also writes <c>ALPN: curl offers</c> before the ClientHello and the
/// <c>SSL Trust Anchors:</c> lines after it, and no <c>change_cipher_spec</c> the server sends
/// below TLS 1.3 (measured with curl 8.18.0, STD-401), so the trace holds the trust event and
/// reports both around the first message.
/// </remarks>
/// <param name="events">Where the messages are reported.</param>
/// <param name="offeredVersion">The highest version the ClientHello offers, by its wire code point.</param>
/// <param name="offeredApplicationProtocols">The protocols the ClientHello offers through ALPN, in preference order.</param>
internal sealed class HandBuiltHandshakeMessageTrace(ITransferEvents events, int offeredVersion, IReadOnlyList<string>? offeredApplicationProtocols = null)
{
    private const int Tls13WireVersion = 0x0304;
    private static readonly FrozenDictionary<SslProtocols, int> WireVersions = new Dictionary<SslProtocols, int>
    {
        [SslProtocols.Tls13] = 0x0304,
        [SslProtocols.Tls12] = 0x0303,
        [TlsVersionRange.Tls11] = 0x0302,
        [TlsVersionRange.Tls10] = 0x0301,
    }.ToFrozenDictionary();

    private readonly List<(TlsMessageEvent Message, bool CarriesOfferedVersion)> _held = [];

    private bool _serverAnswered;

    private int? _negotiatedVersion;

    private TlsTrustEvent? _heldTrust;

    private string? _heldEarlyDataLine;

    /// <summary>Gets a value indicating whether <see cref="ReportAlpnOffer" /> reported the ALPN offer ahead of the ClientHello.</summary>
    internal bool ReportedAlpnOffer { get; private set; }

    /// <summary>Gets the wire code point of a negotiated version.</summary>
    /// <param name="negotiated">The version negotiated.</param>
    /// <returns>The code point; 0 when none was negotiated.</returns>
    internal static int WireVersionOf(SslProtocols negotiated) => WireVersions.GetValueOrDefault(negotiated);

    /// <summary>Holds the trust event, which curl's OpenSSL build writes after the ClientHello rather than before it.</summary>
    /// <param name="trust">The trust the connection is set up with.</param>
    internal void HoldTrust(TlsTrustEvent trust) => _heldTrust = trust;

    /// <summary>
    /// Holds curl's line for the early data it sends, which its OpenSSL build writes between the client's first messages, the
    /// ClientHello and the change_cipher_spec, and the trust lines (measured with curl 8.24.0, BL-7292).
    /// </summary>
    /// <param name="line">The line.</param>
    internal void HoldEarlyDataLine(string line) => _heldEarlyDataLine = line;

    /// <summary>Reports the held early data line and trust event now, for a handshake that ends before it traces its ClientHello.</summary>
    internal void ReportHeldTrust()
    {
        if (_heldEarlyDataLine is { } line)
        {
            _heldEarlyDataLine = null;
            events.ReportInfo(line);
        }

        if (_heldTrust is not { } trust)
        {
            return;
        }

        _heldTrust = null;
        events.ReportTlsTrust(trust);
    }

    /// <summary>Takes one message as <see cref="TlsHandshakeMessageObserver" /> is told it.</summary>
    /// <param name="direction">Whether the client sent or received it.</param>
    /// <param name="contentType">Handshake, change_cipher_spec or, for one the server sent, alert.</param>
    /// <param name="message">The message's bytes.</param>
    internal void Observe(TlsTrafficDirection direction, Tls.TlsContentType contentType, ReadOnlySpan<byte> message)
    {
        var sent = direction == TlsTrafficDirection.Write;
        var carriesOfferedVersion = !_serverAnswered;
        _serverAnswered |= !sent && contentType != Tls.TlsContentType.Alert;
        var reported = new TlsMessageEvent
        {
            ProtocolVersion = _negotiatedVersion ?? 0,
            ContentType = (Protocol.Abstractions.TlsContentType)(int)contentType,
            Sent = sent,
            Bytes = message.ToArray(),
        };
        if (_negotiatedVersion is null)
        {
            _firstUnwrittenSentMessage ??= sent ? _held.Count : null;
            _held.Add((reported, carriesOfferedVersion));
            return;
        }

        ReportUnlessDropped(reported);
    }

    private void ReportUnlessDropped(TlsMessageEvent message)
    {
        if (!_dropsServerChangeCipherSpec || !IsServerChangeCipherSpec(message))
        {
            events.ReportTlsMessage(message);
        }
    }

    // Set for a version below TLS 1.3, for what is held and for a renegotiation's messages alike (ADR-1760).
    private bool _dropsServerChangeCipherSpec;

    // Where the first held message the client has not yet written sits: the handshake tells the trace of a message it
    // sends before the record carrying it is written, but OpenSSL reports the record's header first.
    private int? _firstUnwrittenSentMessage;

    /// <summary>
    /// Makes the transport a traced handshake runs over, which tells the trace of the header of each record that
    /// passes in either direction, as OpenSSL's message callback is told (STD-450, BL-6710).
    /// </summary>
    /// <param name="plaintext">The connection the records travel over.</param>
    /// <param name="refusesReads">Whether every read fails, for a handshake that ends once its ClientHello is out.</param>
    /// <returns>The transport.</returns>
    internal ConnectionStream TransportOver(IConnection plaintext, bool refusesReads = false) => new(plaintext)
    {
        ReceivedRecordHeaders = new TlsRecordHeaderTap(header => ObserveRecordHeader(sent: false, header)),
        SentRecordHeaders = new TlsRecordHeaderTap(header => ObserveRecordHeader(sent: true, header)),
        RefusesReads = refusesReads,
        HoldsWritesUntilFlushed = true,
    };

    /// <summary>
    /// Takes the header of a record as it passes: one the client sends goes ahead of the messages it carries, which the
    /// handshake told the trace of before it wrote the record; one it receives comes before the messages read from it.
    /// </summary>
    /// <param name="sent">Whether the client sent the record.</param>
    /// <param name="header">The record's five-byte header.</param>
    internal void ObserveRecordHeader(bool sent, byte[] header)
    {
        var reported = new TlsMessageEvent
        {
            ProtocolVersion = _negotiatedVersion ?? 0,
            ContentType = Protocol.Abstractions.TlsContentType.RecordHeader,
            Sent = sent,
            Bytes = header,
        };
        if (_negotiatedVersion is not null)
        {
            events.ReportTlsMessage(reported);
            return;
        }

        var at = sent ? _firstUnwrittenSentMessage ?? _held.Count : _held.Count;
        _firstUnwrittenSentMessage = sent ? null : _firstUnwrittenSentMessage;
        _held.Insert(at, (reported, sent && !_serverAnswered));
    }

    /// <summary>
    /// Reports the alert a handshake sends in place of its ClientHello, as curl's OpenSSL build traces it:
    /// marked TLS 1.3, the version OpenSSL's client holds before anything is negotiated, whatever the range
    /// offers (measured with curl 8.18.0 and OpenSSL 3.5.5 for <c>--tls-max 1.1</c> and a refused
    /// <c>--tls13-ciphers</c>, STD-434, BL-6691).
    /// </summary>
    /// <param name="alertRecord">The alert's record, its five-byte header first.</param>
    /// <remarks>The ALPN offer is reported first, as curl sets it up before the alert; nothing is reported without an alert.</remarks>
    internal void ReportAlertSentInPlaceOfHello(byte[]? alertRecord)
    {
        if (alertRecord is null)
        {
            return;
        }

        ReportAlpnOffer();
        ReportSentAlert(alertRecord);
    }

    /// <summary>
    /// Holds, through <see cref="HoldSentAlertInPlaceOfItsRecordHeader" />, the alert the client refused the server's chain
    /// with inside the handshake, when it did; holds nothing when it did not (STD-471, BL-6880).
    /// </summary>
    /// <param name="alert">The alert the chain was refused with, or <see langword="null" />.</param>
    internal void HoldAlertRefusingChainInHandshake(TlsAlertDescription? alert)
    {
        if (alert is { } sent)
        {
            HoldSentAlertInPlaceOfItsRecordHeader(sent);
        }
    }

    /// <summary>
    /// Holds the fatal alert the client sent to refuse the server's chain inside the handshake, which the handshake does
    /// not tell the trace of, in place of the header of the record that carried it: curl 8.24.0's OpenSSL build traces
    /// the alert after the server's Certificate message with the negotiated version, and no header line for its record
    /// (measured with curl 8.24.0 on OpenSSL 3.5.10 and 4.1.1, STD-471, BL-6880).
    /// </summary>
    /// <param name="alert">The alert sent.</param>
    /// <param name="versionCeiling">
    /// The highest version the alert is traced with, or 0 for the version the connection holds: curl 8.24.0 traces an
    /// <c>unexpected_message</c> for a record it cannot accept as TLS 1.2 at most (measured on OpenSSL 3.5.10, STD-434, BL-6911).
    /// </param>
    internal void HoldSentAlertInPlaceOfItsRecordHeader(TlsAlertDescription alert, int versionCeiling = 0)
    {
        DropRecordHeaderOfSentAlert();
        _held.Add((new TlsMessageEvent
        {
            ProtocolVersion = versionCeiling,
            ContentType = Protocol.Abstractions.TlsContentType.Alert,
            Sent = true,
            Bytes = new byte[] { FatalAlertLevel, (byte)alert },
        }, false));
    }

    private const byte FatalAlertLevel = 2;

    /// <summary>
    /// Drops the header of the record the client wrote its alert in, when the alert itself is not traced: an HTTP reply to
    /// the ClientHello is no TLS, and curl 8.24.0 traces nothing of what OpenSSL answers it with (measured on OpenSSL 3.5.10,
    /// STD-434, BL-6911).
    /// </summary>
    internal void DropRecordHeaderOfSentAlert()
    {
        if (_held.Count > 0 && _held[^1].Message is { Sent: true, ContentType: Protocol.Abstractions.TlsContentType.RecordHeader })
        {
            _held.RemoveAt(_held.Count - 1);
        }
    }

    // The alert's record header is traced ahead of the alert, as the record is written (curl 8.24.0, STD-499, BL-6911).
    private void ReportSentAlert(ReadOnlySpan<byte> alertRecord)
    {
        events.ReportTlsMessage(new TlsMessageEvent
        {
            ProtocolVersion = Tls13WireVersion,
            ContentType = Protocol.Abstractions.TlsContentType.RecordHeader,
            Sent = true,
            Bytes = alertRecord[..RecordHeaderLength].ToArray(),
        });
        events.ReportTlsMessage(new TlsMessageEvent
        {
            ProtocolVersion = Tls13WireVersion,
            ContentType = Protocol.Abstractions.TlsContentType.Alert,
            Sent = true,
            Bytes = alertRecord[RecordHeaderLength..].ToArray(),
        });
    }

    private const int RecordHeaderLength = 5;

    private const int Tls12WireVersion = 0x0303;

    /// <summary>
    /// Holds a fatal alert the client sent because it found a failure itself (a record it cannot accept, a message or record
    /// the server cut short), with no line for the header of its record and the version the connection holds, which for an
    /// <c>unexpected_message</c> is TLS 1.2 at most (measured with curl 8.24.0 on OpenSSL 3.5.10, STD-434, BL-6911), unless
    /// what was refused is an alert or one empty record too many (STD-497, ADR-1997).
    /// </summary>
    /// <param name="alert">The alert sent, or that OpenSSL traces for what it found.</param>
    /// <param name="fault">What was wrong with the record or message refused, when that is known.</param>
    internal void HoldAlertOfItsOwn(TlsAlertDescription alert, TlsReadFault? fault = null)
    {
        var isCapped = alert == TlsAlertDescription.UnexpectedMessage && !FaultsKeepingTheVersion.Contains(fault);
        HoldSentAlertInPlaceOfItsRecordHeader(alert, isCapped ? Tls12WireVersion : 0);
    }

    // The faults whose unexpected_message OpenSSL traces with the version in use, not as TLS 1.2 (STD-497, ADR-1997).
    private static readonly TlsReadFault?[] FaultsKeepingTheVersion =
        [TlsReadFault.InvalidAlert, TlsReadFault.TooManyWarningAlerts, TlsReadFault.RecordTooSmall];

    // The cipher lists curl's OpenSSL build applies when it sets the connection up, before its ALPN offer; the
    // trust anchors follow the ClientHello (measured with curl 8.24.0, STD-499, BL-6911). They are reported once,
    // and the held trust no longer carries them. The lines of a session offered again come between them and the ALPN offer (BL-7319).
    internal void ReportCipherSelection()
    {
        if (_heldTrust is not { } trust)
        {
            return;
        }

        if (trust.CipherSelection is { } ciphers)
        {
            events.ReportInfo("Cipher selection: " + ciphers);
        }

        if (trust.Tls13CipherSelection is { } tls13Ciphers)
        {
            events.ReportInfo("TLS 1.3 cipher selection: " + tls13Ciphers);
        }

        _heldTrust = trust with { CipherSelection = null, Tls13CipherSelection = null };
    }

    /// <summary>
    /// Reports the cipher selection and <c>ALPN: curl offers</c> when the ClientHello offers a protocol, as the connection is
    /// set up, before the hello is sent.
    /// </summary>
    internal void ReportAlpnOffer()
    {
        ReportCipherSelection();
        if (offeredApplicationProtocols is not { Count: > 0 })
        {
            return;
        }

        events.ReportInfo("ALPN: curl offers " + string.Join(',', offeredApplicationProtocols));
        ReportedAlpnOffer = true;
    }

    /// <summary>
    /// Reports, in place of the ALPN offer, that the handshake waits for the first write, whose bytes go as early data, and
    /// that its hello offers the session's protocol alone.
    /// </summary>
    /// <param name="applicationProtocol">The protocol the session was made with.</param>
    internal void ReportDeferredHandshake(string applicationProtocol)
    {
        events.ReportInfo($"ALPN: deferred handshake for early data using '{applicationProtocol}'.");
        ReportedAlpnOffer = true;
    }

    /// <summary>Reports the held messages with the version each carries, and every later one as it comes.</summary>
    /// <param name="negotiated">The version negotiated, or <see cref="SslProtocols.None" /> when none was.</param>
    internal void ReportHeld(SslProtocols negotiated)
    {
        var wasNegotiated = WireVersions.TryGetValue(negotiated, out var wireVersion);
        var negotiatedVersion = wasNegotiated ? wireVersion : offeredVersion;
        _negotiatedVersion = negotiatedVersion;
        _dropsServerChangeCipherSpec = wasNegotiated && negotiatedVersion != Tls13WireVersion;
        foreach (var (message, carriesOfferedVersion) in _held)
        {
            ReportHeldMessage(message, carriesOfferedVersion ? offeredVersion : negotiatedVersion);
            ReportHeldTrustAfterAMessage(message);
        }

        _held.Clear();
        ReportHeldTrust();
    }

    // The trust lines follow the ClientHello, not the header of the record that carries it, and with early data the
    // change_cipher_spec sent after the hello.
    private void ReportHeldTrustAfterAMessage(TlsMessageEvent message)
    {
        if (_heldEarlyDataLine is null
            ? message.ContentType != Protocol.Abstractions.TlsContentType.RecordHeader
            : message.ContentType == Protocol.Abstractions.TlsContentType.ChangeCipherSpec)
        {
            ReportHeldTrust();
        }
    }

    // Reports one held message with the version it carries, unless it is the server's change_cipher_spec
    // below TLS 1.3, which curl's OpenSSL build does not print.
    private void ReportHeldMessage(TlsMessageEvent message, int protocolVersion)
    {
        if (_dropsServerChangeCipherSpec && IsServerChangeCipherSpec(message))
        {
            return;
        }

        // A held message with a version of its own, an alert that is traced with a ceiling, keeps the lower of the two.
        events.ReportTlsMessage(message with { ProtocolVersion = message.ProtocolVersion > 0 ? Math.Min(message.ProtocolVersion, protocolVersion) : protocolVersion });
    }

    private static bool IsServerChangeCipherSpec(TlsMessageEvent message) =>
        message is { Sent: false, ContentType: Protocol.Abstractions.TlsContentType.ChangeCipherSpec };
}
