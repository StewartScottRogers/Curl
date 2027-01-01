namespace Curl.Protocol.Abstractions;

/// <summary>
/// What the transfer's TLS options (<c>--tlsv1.x</c>, <c>--tls-max</c>, <c>--ciphers</c>, <c>--cert</c>) leave a handler that runs
/// a TLS 1.2 or DTLS 1.2 handshake itself: the cipher suites it may offer and the client certificate it presents, or the
/// refusal the transfer ends with because they rule the handshake out (ADR-2054).
/// </summary>
/// <remarks>Disposing it releases the client certificates it holds, so it is kept until the handshake is over.</remarks>
public sealed class Tls12HandshakeTerms : IDisposable
{
    private readonly Func<IReadOnlyList<byte[]>, ITls12ClientCertificate?> chooseClientCertificate;

    private readonly IDisposable? clientCertificates;

    private Tls12HandshakeTerms(CurlExitCode exitCode, string? errorMessage, IReadOnlyList<ushort> cipherSuites, Func<IReadOnlyList<byte[]>, ITls12ClientCertificate?> chooseClientCertificate, IDisposable? clientCertificates)
    {
        ExitCode = exitCode;
        ErrorMessage = errorMessage;
        CipherSuites = cipherSuites;
        this.chooseClientCertificate = chooseClientCertificate;
        this.clientCertificates = clientCertificates;
    }

    /// <summary>Gets a value indicating whether the options rule the handshake out.</summary>
    public bool IsRefused => ExitCode != CurlExitCode.Ok;

    /// <summary>Gets the exit code a refused handshake ends the transfer with, or <see cref="CurlExitCode.Ok" />.</summary>
    public CurlExitCode ExitCode { get; }

    /// <summary>Gets the message of a refusal, or <see langword="null" />.</summary>
    public string? ErrorMessage { get; }

    /// <summary>Gets the cipher suites the handshake may offer, in the handler's order; none when it is refused.</summary>
    public IReadOnlyList<ushort> CipherSuites { get; }

    /// <summary>Gives the terms of a handshake the options allow.</summary>
    /// <param name="cipherSuites">The cipher suites it may offer.</param>
    /// <param name="chooseClientCertificate">Chooses the client certificate by the DER names of the authorities the server's CertificateRequest lists.</param>
    /// <param name="clientCertificates">What to dispose with the terms, or <see langword="null" />.</param>
    /// <returns>The terms.</returns>
    public static Tls12HandshakeTerms Allowed(IReadOnlyList<ushort> cipherSuites, Func<IReadOnlyList<byte[]>, ITls12ClientCertificate?> chooseClientCertificate, IDisposable? clientCertificates = null)
    {
        ArgumentNullException.ThrowIfNull(cipherSuites);
        ArgumentNullException.ThrowIfNull(chooseClientCertificate);
        return new Tls12HandshakeTerms(CurlExitCode.Ok, null, cipherSuites, chooseClientCertificate, clientCertificates);
    }

    /// <summary>Gives the terms of a handshake the options rule out.</summary>
    /// <param name="exitCode">The curl exit code; never <see cref="CurlExitCode.Ok" />.</param>
    /// <param name="errorMessage">What ruled it out.</param>
    /// <returns>The refusal.</returns>
    public static Tls12HandshakeTerms Refused(CurlExitCode exitCode, string errorMessage)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(exitCode, CurlExitCode.Ok);
        ArgumentNullException.ThrowIfNull(errorMessage);
        return new Tls12HandshakeTerms(exitCode, errorMessage, [], _ => null, null);
    }

    /// <summary>Gives the client certificate to present to a server that asks for one.</summary>
    /// <param name="certificateAuthorities">The DER names of the authorities its CertificateRequest lists; empty when it lists none.</param>
    /// <returns>The certificate, or <see langword="null" /> when the options give none.</returns>
    public ITls12ClientCertificate? ClientCertificateFor(IReadOnlyList<byte[]> certificateAuthorities) => chooseClientCertificate(certificateAuthorities);

    /// <inheritdoc />
    public void Dispose() => clientCertificates?.Dispose();
}
