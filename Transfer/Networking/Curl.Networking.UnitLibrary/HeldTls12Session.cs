using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// A session of TLS 1.2 or below that <see cref="TlsSessionCache" /> holds for later connections of the run (BL-7291). It is never
/// written to a <c>--ssl-sessions</c> file.
/// </summary>
/// <param name="Session">The session.</param>
/// <param name="ServerCertificate">The DER of the certificate the server proved itself with in the full handshake that made the session, or <see langword="null" /> when it sent none.</param>
/// <param name="MadeAt">When that full handshake completed: resuming the session does not make it younger.</param>
internal sealed record HeldTls12Session(Tls12Session Session, byte[]? ServerCertificate, DateTimeOffset MadeAt)
{
    /// <summary>How long OpenSSL's client keeps a session, unless the server's ticket names a shorter time.</summary>
    internal static readonly TimeSpan MaximumAge = TimeSpan.FromSeconds(7200);

    /// <summary>Gets OpenSSL's <c>X509_V_</c> code for that certificate, which a resumed handshake reports again; zero when it verified.</summary>
    internal uint VerifyResult { get; init; }

    /// <summary>Gets the key exchange group of that full handshake, which a resumed one has none of; <see langword="null" /> when it had none.</summary>
    internal ushort? NegotiatedGroup { get; init; }

    /// <summary>Gets a value indicating whether a server could resume the session: it gave a ticket or a session ID.</summary>
    internal bool CanBeOffered => Session.Ticket is not null || Session.SessionId.Length > 0;

    /// <summary>Returns whether the session is too old to offer.</summary>
    /// <param name="now">The time it would be offered.</param>
    /// <returns><see langword="true" /> when it is.</returns>
    internal bool HasExpired(DateTimeOffset now) => now - MadeAt >= Lifetime;

    private TimeSpan Lifetime =>
        Session.TicketLifetimeHint is > 0 and < 7200 and var seconds ? TimeSpan.FromSeconds(seconds) : MaximumAge;
}
