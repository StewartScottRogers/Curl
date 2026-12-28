using System.Net.Security;

using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// OpenSSL's Suite B mode (RFC 6460), which a cipher string starting <c>SUITEB128</c>, <c>SUITEB128ONLY</c>,
/// <c>SUITEB128C2</c> or <c>SUITEB192</c> turns on: its suites, groups and signature schemes replace every other list
/// (BL-7460, measured from the ClientHello of curl 8.24.0 on OpenSSL 3.5.10).
/// </summary>
internal sealed class OpenSslSuiteB
{
    private const TlsCipherSuite Aes128 = TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_128_GCM_SHA256;

    private const TlsCipherSuite Aes256 = TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_256_GCM_SHA384;

    // A longer name stands before its own beginning: OpenSSL compares the start of the value and ignores the rest.
    private static readonly OpenSslSuiteB[] Modes =
    [
        new("SUITEB128ONLY", [Aes128], [TlsNamedGroup.Secp256r1], [TlsSignatureScheme.EcdsaSecp256r1Sha256]),
        new("SUITEB128C2", [Aes256], [TlsNamedGroup.Secp256r1, TlsNamedGroup.Secp384r1], [TlsSignatureScheme.EcdsaSecp256r1Sha256, TlsSignatureScheme.EcdsaSecp384r1Sha384]),
        new("SUITEB128", [Aes128, Aes256], [TlsNamedGroup.Secp256r1, TlsNamedGroup.Secp384r1], [TlsSignatureScheme.EcdsaSecp256r1Sha256, TlsSignatureScheme.EcdsaSecp384r1Sha384]),
        new("SUITEB192", [Aes256], [TlsNamedGroup.Secp384r1], [TlsSignatureScheme.EcdsaSecp384r1Sha384]),
    ];

    private readonly ushort[] _groups;

    private readonly ushort[] _signatureSchemes;

    private OpenSslSuiteB(string name, TlsCipherSuite[] suites, ushort[] groups, ushort[] signatureSchemes)
    {
        Name = name;
        Suites = suites;
        _groups = groups;
        _signatureSchemes = signatureSchemes;
    }

    /// <summary>Gets the word that turns this mode on.</summary>
    public string Name { get; }

    /// <summary>Gets the TLS 1.2 suites it offers.</summary>
    public IReadOnlyList<TlsCipherSuite> Suites { get; }

    /// <summary>Returns whether the mode allows keys on the curve of <paramref name="group" />.</summary>
    /// <param name="group">A TLS named group.</param>
    /// <returns>Whether the mode offers the group.</returns>
    public bool Allows(ushort group) => _groups.Contains(group);

    /// <summary>Returns the mode a cipher string starts with, or <see langword="null" />.</summary>
    /// <param name="cipherString">A <c>--ciphers</c> or <c>CipherString</c> value.</param>
    /// <returns>The mode.</returns>
    public static OpenSslSuiteB? NamedBy(string cipherString) =>
        Modes.FirstOrDefault(mode => cipherString.StartsWith(mode.Name, StringComparison.Ordinal));

    /// <summary>
    /// Returns the mode a handshake runs in: the one <c>--ciphers</c> names, which curl hands OpenSSL only when the range
    /// reaches below TLS 1.3, else the one the system's <c>openssl.cnf</c> turned on, which no later list turns off.
    /// </summary>
    /// <param name="options">The handshake's options.</param>
    /// <returns>The mode, or <see langword="null" />.</returns>
    public static OpenSslSuiteB? Of(TlsClientOptions options) =>
        (options.Ciphers is null || options.MinimumVersion is TlsVersion.Tls13 ? null : NamedBy(options.Ciphers)) ?? options.SystemPolicy.SuiteB;

    /// <summary>
    /// Returns <paramref name="profile" /> with the mode's groups and signature schemes, over what <c>--curves</c> and
    /// <c>--sigalgs</c> name. The key shares stay the profile's own, even for groups the hello then does not list; where a
    /// groups list was named, one share is sent, for the mode's first group.
    /// </summary>
    /// <param name="profile">The profile with the options applied.</param>
    /// <param name="namesGroups">Whether <c>--curves</c> or <c>openssl.cnf</c> named a groups list.</param>
    /// <returns>The profile to offer.</returns>
    public ClientHelloProfile Narrow(ClientHelloProfile profile, bool namesGroups) => profile with
    {
        SupportedGroups = _groups,
        KeyShareGroups = namesGroups ? [_groups[0]] : profile.KeyShareGroups,
        SignatureAlgorithms = _signatureSchemes,
    };
}
