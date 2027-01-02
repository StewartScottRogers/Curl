namespace Curl.Protocol.Abstractions;

/// <summary>
/// What the transfer's TLS options (<c>--tlsv1.x</c>, <c>--tls-max</c>, <c>--ciphers</c>, <c>--tls13-ciphers</c>, <c>--curves</c>, <c>--sigalgs</c>,
/// <c>--cert</c>, <c>--cert-status</c>) leave a handler that runs a TLS 1.2, DTLS 1.2 or QUIC handshake itself: the cipher suites, groups and signature schemes it may offer and the client
/// certificate it presents, and whether the server must staple a good OCSP response (ADR-2061), or the refusal the transfer ends with because they rule the handshake out (ADR-2054, ADR-2057).
/// </summary>
/// <remarks>Disposing it releases the client certificates it holds, so it is kept until the handshake is over.</remarks>
public sealed class OwnHandshakeTerms : IDisposable
{
    private Func<IReadOnlyList<byte[]>, IOwnHandshakeClientCertificate?> chooseClientCertificate;

    private readonly IDisposable? clientCertificates;

    private OwnHandshakeTerms(CurlExitCode exitCode, string? errorMessage, IReadOnlyList<ushort> cipherSuites, Func<IReadOnlyList<byte[]>, IOwnHandshakeClientCertificate?> chooseClientCertificate, IDisposable? clientCertificates, OfferedTlsGroups? groups, StapledStatusRefusal? refusalOfStapledStatus, IReadOnlyList<ushort>? signatureSchemes)
    {
        SignatureSchemes = signatureSchemes;
        ExitCode = exitCode;
        ErrorMessage = errorMessage;
        CipherSuites = cipherSuites;
        Groups = groups;
        RefusalOfStapledStatus = refusalOfStapledStatus;
        this.chooseClientCertificate = chooseClientCertificate;
        this.clientCertificates = clientCertificates;
    }

    /// <summary>Gets a value indicating whether the options rule the handshake out.</summary>
    public bool IsRefused => ExitCode != CurlExitCode.Ok;

    /// <summary>Gets the exit code a refused handshake ends the transfer with, or <see cref="CurlExitCode.Ok" />.</summary>
    public CurlExitCode ExitCode { get; }

    /// <summary>Gets the message of a refusal, or <see langword="null" />.</summary>
    public string? ErrorMessage { get; }

    /// <summary>Gets the cipher suites the handshake may offer, in order of preference; none when it is refused.</summary>
    public IReadOnlyList<ushort> CipherSuites { get; }

    /// <summary>Gets the groups the handshake offers, or <see langword="null" /> for the handler's own.</summary>
    public OfferedTlsGroups? Groups { get; }

    /// <summary>
    /// Gets the signature schemes the options leave, of which a handler offers those it verifies, or <see langword="null" />
    /// for the handler's own. Only a TLS 1.2 or DTLS 1.2 handshake's terms give them.
    /// </summary>
    public IReadOnlyList<ushort>? SignatureSchemes { get; }

    /// <summary>
    /// Gets what judges the OCSP response the handshake must ask the server to staple, or <see langword="null" /> without
    /// <c>--cert-status</c>. Only a QUIC handshake's terms give it.
    /// </summary>
    public StapledStatusRefusal? RefusalOfStapledStatus { get; }

    /// <summary>Gives the terms of a handshake the options allow.</summary>
    /// <param name="cipherSuites">The cipher suites it may offer.</param>
    /// <param name="chooseClientCertificate">Chooses the client certificate by the DER names of the authorities the server's CertificateRequest lists.</param>
    /// <param name="clientCertificates">What to dispose with the terms, or <see langword="null" />.</param>
    /// <param name="groups">The groups it offers, or <see langword="null" /> for the handler's own.</param>
    /// <param name="refusalOfStapledStatus">Judges the stapled OCSP response under <c>--cert-status</c>, or <see langword="null" /> to ask for none.</param>
    /// <param name="signatureSchemes">The signature schemes the options leave, or <see langword="null" /> for the handler's own.</param>
    /// <returns>The terms.</returns>
    public static OwnHandshakeTerms Allowed(IReadOnlyList<ushort> cipherSuites, Func<IReadOnlyList<byte[]>, IOwnHandshakeClientCertificate?> chooseClientCertificate, IDisposable? clientCertificates = null, OfferedTlsGroups? groups = null, StapledStatusRefusal? refusalOfStapledStatus = null, IReadOnlyList<ushort>? signatureSchemes = null)
    {
        ArgumentNullException.ThrowIfNull(cipherSuites);
        ArgumentNullException.ThrowIfNull(chooseClientCertificate);
        return new OwnHandshakeTerms(CurlExitCode.Ok, null, cipherSuites, chooseClientCertificate, clientCertificates, groups, refusalOfStapledStatus, signatureSchemes);
    }

    /// <summary>Gives the terms of a handshake the options rule out.</summary>
    /// <param name="exitCode">The curl exit code; never <see cref="CurlExitCode.Ok" />.</param>
    /// <param name="errorMessage">What ruled it out.</param>
    /// <returns>The refusal.</returns>
    public static OwnHandshakeTerms Refused(CurlExitCode exitCode, string errorMessage)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(exitCode, CurlExitCode.Ok);
        ArgumentNullException.ThrowIfNull(errorMessage);
        return new OwnHandshakeTerms(exitCode, errorMessage, [], _ => null, null, null, null, null);
    }

    /// <summary>Gives the refusal of a provider that cannot tell the options apart from its own handshake, exit 35.</summary>
    /// <returns>The refusal.</returns>
    internal static OwnHandshakeTerms Unknown() =>
        Refused(CurlExitCode.SslConnectError, "This TLS provider cannot say what the TLS options allow apart from a handshake");

    /// <summary>Gives the client certificate to present to a server that asks for one.</summary>
    /// <param name="certificateAuthorities">The DER names of the authorities its CertificateRequest lists; empty when it lists none.</param>
    /// <returns>The certificate, or <see langword="null" /> when the options give none or the terms are disposed.</returns>
    public IOwnHandshakeClientCertificate? ClientCertificateFor(IReadOnlyList<byte[]> certificateAuthorities) => chooseClientCertificate(certificateAuthorities);

    /// <inheritdoc />
    public void Dispose()
    {
        chooseClientCertificate = _ => null;
        clientCertificates?.Dispose();
    }
}
