namespace Curl.Tls;

/// <summary>
/// Builds the TLS 1.3 ClientHello from <see cref="Tls13ClientSettings" />: the extensions
/// in the settings' order, and <see cref="PaddingExtension.DataLengthFor" />'s rule where
/// the order lists <c>padding</c>.
/// </summary>
internal sealed class Tls13ClientHelloBuilder(Tls13ClientSettings settings, byte[] random, byte[] legacySessionId)
{
    /// <summary>The TLS 1.3 version code point.</summary>
    public const ushort Tls13Version = 0x0304;

    /// <summary>The <c>legacy_version</c> every TLS 1.3 hello carries.</summary>
    public const ushort LegacyVersion = 0x0303;


    /// <summary>
    /// Returns the ClientHello offering <paramref name="shares" />, echoing <paramref name="cookie" />
    /// and, with <paramref name="psk" />, ending in <c>pre_shared_key</c> (RFC 8446 section
    /// 4.2.11) with a zero binder the caller replaces; <c>padding</c> counts the binder.
    /// </summary>
    /// <param name="shares">The key shares to send.</param>
    /// <param name="cookie">The HelloRetryRequest's cookie, or <see langword="null" />.</param>
    /// <param name="psk">The ticket to offer, or <see langword="null" />.</param>
    /// <param name="encryptedClientHello">The <c>encrypted_client_hello</c> sent at its place in the order (RFC 9849), or <see langword="null" /> to send none.</param>
    /// <returns>The ClientHello.</returns>
    public ClientHello Build(IReadOnlyList<KeyShareEntry> shares, byte[]? cookie, Tls13PskOffer? psk = null, TlsExtension? encryptedClientHello = null)
    {
        List<TlsExtension> extensions = [];
        int paddingIndex = BuildOrderedExtensions(extensions, shares, cookie, psk?.EarlyData == true, encryptedClientHello);
        extensions.AddRange(LowerVersionExtensions());
        extensions.AddRange(settings.FixedExtensions.Where(fixedExtension => !settings.ExtensionOrder.Contains(fixedExtension.Type)));
        if (psk is not null)
        {
            extensions.Add(PreSharedKeyExtension.EncodeOffered(new OfferedPsks([psk.Identity], [new byte[psk.BinderLength]])));
        }

        ClientHello hello = Create(extensions);
        return paddingIndex < 0 ? hello : Pad(hello, extensions, paddingIndex);
    }

    /// <summary>Adds the extensions of <see cref="Tls13ClientSettings.ExtensionOrder" /> in that order, and returns where <c>padding</c> goes, or -1 when it is not in the order.</summary>
    private int BuildOrderedExtensions(List<TlsExtension> extensions, IReadOnlyList<KeyShareEntry> shares, byte[]? cookie, bool earlyData, TlsExtension? encryptedClientHello)
    {
        int paddingIndex = -1;
        foreach (TlsExtensionType type in settings.ExtensionOrder)
        {
            if (type == TlsExtensionType.Padding)
            {
                paddingIndex = extensions.Count;
                continue;
            }

            TlsExtension? extension = type == TlsExtensionType.EncryptedClientHello ? encryptedClientHello : BuildExtension(type, shares, cookie, earlyData);
            if (extension is not null)
            {
                extensions.Add(extension);
            }
        }

        return paddingIndex;
    }


    private ClientHello Pad(ClientHello hello, List<TlsExtension> extensions, int paddingIndex)
    {
        if (PaddingExtension.DataLengthFor(hello.Encode().Length) is not { } length)
        {
            return hello;
        }

        extensions.Insert(paddingIndex, PaddingExtension.Encode(length));
        return Create(extensions);
    }

    private ClientHello Create(List<TlsExtension> extensions) =>
        new(LegacyVersion, random, legacySessionId, OfferedCipherSuites(), [0], [.. extensions]);

    /// <summary>The TLS 1.3 suites, then any <see cref="Tls13ClientSettings.LowerVersions" /> suites, then with <see cref="Tls13ClientSettings.OfferEmptyRenegotiationInfoScsv" /> <c>00ff</c>, each code once.</summary>
    private ushort[] OfferedCipherSuites() =>
        [.. settings.CipherSuites.Concat(settings.LowerVersions?.OfferedCipherSuites ?? []).Concat(settings.OfferEmptyRenegotiationInfoScsv ? [Tls12CipherSuite.EmptyRenegotiationInfoScsv] : []).Distinct()];

    /// <summary>TLS 1.3, then with <see cref="Tls13ClientSettings.LowerVersions" /> every version from its ceiling down to its minimum.</summary>
    private ushort[] OfferedVersions()
    {
        Tls12ClientSettings? lower = settings.LowerVersions;
        if (lower is null)
        {
            return [Tls13Version];
        }

        int count = lower.MaximumVersion - lower.MinimumVersion + 1;
        return [Tls13Version, .. Enumerable.Range(0, count).Select(step => (ushort)((ushort)lower.MaximumVersion - step))];
    }

    /// <summary>The TLS 1.2-and-below extensions (<c>renegotiation_info</c>, <c>ec_point_formats</c> and the rest) the TLS 1.3 settings build no counterpart of.</summary>
    private IEnumerable<TlsExtension> LowerVersionExtensions() =>
        settings.LowerVersions is not { } lower
            ? []
            : Tls12ClientHelloBuilder.BuildUnpadded(lower, random, legacySessionId).Extensions.Where(extension =>
                !settings.ExtensionOrder.Contains(extension.Type) && settings.FixedExtensions.All(fixedExtension => fixedExtension.Type != extension.Type));

    private TlsExtension? BuildExtension(TlsExtensionType type, IReadOnlyList<KeyShareEntry> shares, byte[]? cookie, bool earlyData) => type switch
    {
        TlsExtensionType.SupportedGroups => SupportedGroupsExtension.Encode(settings.SupportedGroups),
        TlsExtensionType.KeyShare => KeyShareExtension.EncodeClientShares(shares),
        TlsExtensionType.SupportedVersions => SupportedVersionsExtension.EncodeOffered(OfferedVersions()),
        _ => BuildResumptionExtension(type, cookie, earlyData),
    };

    /// <summary>The <c>early_data</c> indication when 0-RTT is offered, and <c>psk_key_exchange_modes</c> offering <c>psk_dhe_ke</c> unless fixed.</summary>
    private TlsExtension? BuildResumptionExtension(TlsExtensionType type, byte[]? cookie, bool earlyData) => type switch
    {
        TlsExtensionType.EarlyData => earlyData ? EarlyDataExtension.EncodeIndication() : null,
        TlsExtensionType.PskKeyExchangeModes => FindFixedExtension(type) ?? PskKeyExchangeModesExtension.Encode([PskKeyExchangeModesExtension.PskDheKe]),
        _ => BuildSignatureOrCookieExtension(type, cookie),
    };

    private TlsExtension? BuildSignatureOrCookieExtension(TlsExtensionType type, byte[]? cookie) => type switch
    {
        TlsExtensionType.SignatureAlgorithms => SignatureAlgorithmsExtension.Encode([.. settings.SignatureAlgorithms.Union(settings.LowerVersions?.SignatureAlgorithms ?? [])]),
        TlsExtensionType.Cookie => EchoCookie(cookie),
        TlsExtensionType.CompressCertificate => BuildCompressCertificate(),
        _ => BuildOptionalExtension(type),
    };

    private static TlsExtension? EchoCookie(byte[]? cookie) => cookie is null ? null : CookieExtension.Encode(cookie);

    private TlsExtension? BuildOptionalExtension(TlsExtensionType type) => type switch
    {
        TlsExtensionType.ServerName => settings.ServerName is null ? null : ServerNameExtension.EncodeHostName(settings.ServerName),
        TlsExtensionType.ApplicationLayerProtocolNegotiation => settings.ApplicationProtocols.Count == 0
            ? null
            : ApplicationLayerProtocolNegotiationExtension.Encode(settings.ApplicationProtocols),
        _ => BuildStatusOrPostHandshakeAuthExtension(type),
    };

    /// <summary>The <c>status_request</c>, <c>post_handshake_auth</c> and <c>session_ticket</c> extensions, or for any other type the fixed extension of that type.</summary>
    private TlsExtension? BuildStatusOrPostHandshakeAuthExtension(TlsExtensionType type) => type switch
    {
        TlsExtensionType.SessionTicket => BuildSessionTicket(),
        TlsExtensionType.StatusRequest => BuildStatusRequest(),
        TlsExtensionType.PostHandshakeAuth => PostHandshakeAuthExtension.Encode(),
        _ => FindFixedExtension(type),
    };

    /// <summary>The ticket of the TLS 1.2 session <see cref="Tls13ClientSettings.LowerVersions" /> resumes, else the fixed extension.</summary>
    private TlsExtension? BuildSessionTicket() => settings.LowerVersions?.SessionToResume?.Ticket is { } ticket
        ? SessionTicketExtension.Encode(ticket)
        : FindFixedExtension(TlsExtensionType.SessionTicket);

    /// <summary>With <see cref="Tls13ClientSettings.CertificateCompressionAlgorithms" />, the algorithms the client decompresses (RFC 8879).</summary>
    private TlsExtension? BuildCompressCertificate() => settings.CertificateCompressionAlgorithms.Count > 0
        ? CompressCertificateExtension.Encode(settings.CertificateCompressionAlgorithms)
        : FindFixedExtension(TlsExtensionType.CompressCertificate);

    /// <summary>With <see cref="Tls13ClientSettings.RequestOcspStatus" />, an OCSP request naming no responders and no extensions, as OpenSSL sends.</summary>
    private TlsExtension? BuildStatusRequest() => settings.RequestOcspStatus
        ? StatusRequestExtension.EncodeOcspRequest(new OcspStatusRequest([], []))
        : FindFixedExtension(TlsExtensionType.StatusRequest);

    private TlsExtension? FindFixedExtension(TlsExtensionType type) =>
        settings.FixedExtensions.FirstOrDefault(fixedExtension => fixedExtension.Type == type);
}
