using System.Security.Authentication;

namespace Curl.Networking;

/// <summary>
/// Turns the minimum and ceiling of <see cref="TlsClientOptions" /> into the
/// <see cref="SslProtocols" /> set <see cref="SslStreamTlsProvider" /> offers.
/// </summary>
/// <remarks>
/// This is the one place in <c>Curl.Networking.UnitLibrary</c> that names the TLS 1.0 and
/// TLS 1.1 members .NET marks obsolete (<c>SYSLIB0039</c>): curl still offers them on
/// request, so the provider asks <see cref="System.Net.Security.SslStream" /> for them, and
/// whether the operating system's TLS stack will negotiate them is its answer to give
/// (BL-502). Where it refuses and an official curl build connects, the hand-built TLS client
/// of BL-714 closes the gap.
/// </remarks>
internal static class TlsVersionRange
{
#pragma warning disable SYSLIB0039 // curl still offers TLS 1.0 and 1.1 on request; see the remarks.
    /// <summary>TLS 1.0, <see cref="SslProtocols.Tls" />.</summary>
    internal const SslProtocols Tls10 = SslProtocols.Tls;

    /// <summary>TLS 1.1, <see cref="SslProtocols.Tls11" />.</summary>
    internal const SslProtocols Tls11 = SslProtocols.Tls11;
#pragma warning restore SYSLIB0039

    /// <summary>
    /// The versions to offer, from <paramref name="minimum" /> up to <paramref name="maximum" />.
    /// </summary>
    /// <param name="minimum">
    /// The lowest version; <see cref="TlsVersion.SystemDefault" /> starts the range at
    /// <see cref="DefaultMinimumUnder" /> the ceiling: TLS 1.2, or the ceiling itself when it is
    /// below TLS 1.2 (CGR-004, STD-330).
    /// </param>
    /// <param name="maximum">The highest version; <see cref="TlsVersion.SystemDefault" /> is TLS 1.3.</param>
    /// <returns>
    /// Every version in the range, never <see cref="SslProtocols.None" />, which would let the
    /// operating system offer TLS 1.0 and TLS 1.1 too.
    /// </returns>
    /// <exception cref="ArgumentException">Both ends are set and the minimum is above the ceiling.</exception>
    internal static SslProtocols ToSslProtocols(TlsVersion minimum, TlsVersion maximum)
    {
        var highest = maximum == TlsVersion.SystemDefault ? TlsVersion.Tls13 : maximum;
        var lowest = minimum == TlsVersion.SystemDefault ? DefaultMinimumUnder(highest) : minimum;
        if (lowest > highest)
        {
            throw new ArgumentException($"The minimum TLS version {minimum} is above the ceiling {maximum}.", nameof(minimum));
        }

        return EveryVersionBetween(lowest, highest);
    }

    /// <summary>
    /// The minimum curl uses when no <c>--tlsv1.x</c> option sets one: TLS 1.2, or
    /// <paramref name="ceiling" /> when it is below TLS 1.2. Measured 2026-12-07 (BL-6484,
    /// STD-330): curl 8.23.0's Schannel build with <c>--tls-max 1.2</c> refuses a TLS 1.0 or
    /// TLS 1.1-only server with SEC_E_ALGORITHM_MISMATCH, and with <c>--tls-max 1.1</c> connects
    /// to a TLS 1.1 server but not a TLS 1.0 one; curl 8.18.0's OpenSSL build with
    /// <c>--ciphers DEFAULT@SECLEVEL=0</c> does the same.
    /// </summary>
    /// <param name="ceiling">The highest version offered, never <see cref="TlsVersion.SystemDefault" />.</param>
    /// <returns>The lowest version to offer.</returns>
    internal static TlsVersion DefaultMinimumUnder(TlsVersion ceiling) =>
        ceiling < TlsVersion.Tls12 ? ceiling : TlsVersion.Tls12;

    private static SslProtocols EveryVersionBetween(TlsVersion lowest, TlsVersion highest)
    {
        var offered = SslProtocols.None;
        for (var version = lowest; version <= highest; version++)
        {
            offered |= ToSslProtocol(version);
        }

        return offered;
    }

    private static SslProtocols ToSslProtocol(TlsVersion version) => version switch
    {
        TlsVersion.Tls10 => Tls10,
        TlsVersion.Tls11 => Tls11,
        TlsVersion.Tls12 => SslProtocols.Tls12,
        _ => SslProtocols.Tls13,
    };
}
