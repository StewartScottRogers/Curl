using Curl.Extended.Protocol.Coap.Client;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Extended.Protocol.Coap.Dtls.Handshake;

/// <summary>What one handshake offers of what the client can run, under the transfer's TLS options (ADR-2065).</summary>
/// <param name="CipherSuites">The cipher suites, in the terms' order.</param>
/// <param name="SignatureSchemes">The signature schemes offered and accepted, in preference order.</param>
internal sealed record DtlsOffer(IReadOnlyList<ushort> CipherSuites, IReadOnlyList<ushort> SignatureSchemes)
{
    /// <summary>The failure when the options leave out the one group the handshake runs.</summary>
    public const string GroupRuledOut = "the TLS options (--curves, or the system's settings) leave out secp256r1, the only key exchange group this handshake runs";

    /// <summary>The failure when the options leave no scheme the handshake can verify for any suite left.</summary>
    public const string SignatureSchemesRuledOut = "the TLS options (--sigalgs, or the system's settings) leave no signature scheme this handshake verifies for its cipher suites";

    /// <summary>Gives what <paramref name="terms" /> leave: a suite stays only with a scheme its server can sign with.</summary>
    /// <param name="terms">What the TLS options allow.</param>
    /// <returns>The offer.</returns>
    /// <exception cref="CoapException">The options leave nothing to offer, exit 35; nothing has been sent.</exception>
    public static DtlsOffer Under(OwnHandshakeTerms terms)
    {
        if (terms.Groups is { } groups && !groups.Supported.Contains(TlsNamedGroup.Secp256r1))
        {
            throw new CoapException(CurlExitCode.SslConnectError, GroupRuledOut);
        }

        ushort[] schemes = [.. DtlsServerKeyExchangeSignature.Schemes.Where(scheme => terms.SignatureSchemes?.Contains(scheme) ?? true)];
        bool signsEcdsa = schemes.Contains(TlsSignatureScheme.EcdsaSecp256r1Sha256);
        bool signsRsa = schemes.Any(scheme => scheme != TlsSignatureScheme.EcdsaSecp256r1Sha256);
        ushort[] suites = [.. terms.CipherSuites.Where(suite => suite == DtlsClientHello.EcdheRsaWithAes128GcmSha256 ? signsRsa : signsEcdsa)];
        return suites.Length == 0
            ? throw new CoapException(CurlExitCode.SslConnectError, SignatureSchemesRuledOut)
            : new DtlsOffer(suites, schemes);
    }
}
