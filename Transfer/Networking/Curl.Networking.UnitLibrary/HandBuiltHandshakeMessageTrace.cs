using System.Collections.Frozen;
using System.Security.Authentication;

using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Turns what a hand-built handshake's <see cref="TlsHandshakeMessageObserver" /> is told into
/// the OpenSSL build's <see cref="TlsMessageEvent" />s, which <c>-v</c> words as OpenSSL's
/// message callback trace (ADR-0983, BL-4009). OpenSSL's callback carries the connection's
/// version, not the record's: the highest version offered until the server answers, the
/// negotiated one from the server's first message on. That version is known only once the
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

    private readonly List<(TlsMessageEvent Message, bool BeforeServerAnswered)> _held = [];

    private bool _serverAnswered;

    private int? _negotiatedVersion;

    private TlsTrustEvent? _heldTrust;

    /// <summary>Gets a value indicating whether <see cref="ReportAlpnOffer" /> reported the ALPN offer ahead of the ClientHello.</summary>
    internal bool ReportedAlpnOffer { get; private set; }

    /// <summary>Gets the wire code point of a negotiated version.</summary>
    /// <param name="negotiated">The version negotiated.</param>
    /// <returns>The code point; 0 when none was negotiated.</returns>
    internal static int WireVersionOf(SslProtocols negotiated) => WireVersions.GetValueOrDefault(negotiated);

    /// <summary>Holds the trust event, which curl's OpenSSL build writes after the ClientHello rather than before it.</summary>
    /// <param name="trust">The trust the connection is set up with.</param>
    internal void HoldTrust(TlsTrustEvent trust) => _heldTrust = trust;

    /// <summary>Reports the held trust event now, for a handshake that ends before it traces its ClientHello.</summary>
    internal void ReportHeldTrust()
    {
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
        var beforeServerAnswered = sent && !_serverAnswered;
        _serverAnswered |= !sent;
        var reported = new TlsMessageEvent
        {
            ProtocolVersion = _negotiatedVersion ?? 0,
            ContentType = (Protocol.Abstractions.TlsContentType)(int)contentType,
            Sent = sent,
            Bytes = message.ToArray(),
        };
        if (_negotiatedVersion is null)
        {
            _held.Add((reported, beforeServerAnswered));
            return;
        }

        events.ReportTlsMessage(reported);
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

    private void ReportSentAlert(ReadOnlySpan<byte> alertRecord) =>
        events.ReportTlsMessage(new TlsMessageEvent
        {
            ProtocolVersion = Tls13WireVersion,
            ContentType = Protocol.Abstractions.TlsContentType.Alert,
            Sent = true,
            Bytes = alertRecord[RecordHeaderLength..].ToArray(),
        });

    private const int RecordHeaderLength = 5;

    /// <summary>Reports <c>ALPN: curl offers</c> when the ClientHello offers a protocol, as the connection is set up, before the hello is sent.</summary>
    internal void ReportAlpnOffer()
    {
        if (offeredApplicationProtocols is not { Count: > 0 })
        {
            return;
        }

        events.ReportInfo("ALPN: curl offers " + string.Join(',', offeredApplicationProtocols));
        ReportedAlpnOffer = true;
    }

    /// <summary>Reports the held messages with the version each carries, and every later one as it comes.</summary>
    /// <param name="negotiated">The version negotiated, or <see cref="SslProtocols.None" /> when none was.</param>
    internal void ReportHeld(SslProtocols negotiated)
    {
        var wasNegotiated = WireVersions.TryGetValue(negotiated, out var wireVersion);
        var negotiatedVersion = wasNegotiated ? wireVersion : offeredVersion;
        _negotiatedVersion = negotiatedVersion;
        var dropsServerChangeCipherSpec = wasNegotiated && negotiatedVersion != Tls13WireVersion;
        foreach (var (message, beforeServerAnswered) in _held)
        {
            ReportHeldMessage(message, beforeServerAnswered ? offeredVersion : negotiatedVersion, dropsServerChangeCipherSpec);
            ReportHeldTrust();
        }

        _held.Clear();
        ReportHeldTrust();
    }

    // Reports one held message with the version it carries, unless it is the server's change_cipher_spec
    // below TLS 1.3, which curl's OpenSSL build does not print.
    private void ReportHeldMessage(TlsMessageEvent message, int protocolVersion, bool dropsServerChangeCipherSpec)
    {
        if (dropsServerChangeCipherSpec && IsServerChangeCipherSpec(message))
        {
            return;
        }

        events.ReportTlsMessage(message with { ProtocolVersion = protocolVersion });
    }

    private static bool IsServerChangeCipherSpec(TlsMessageEvent message) =>
        message is { Sent: false, ContentType: Protocol.Abstractions.TlsContentType.ChangeCipherSpec };
}
