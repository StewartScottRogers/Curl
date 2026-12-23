namespace Curl.Authentication;

/// <summary>
/// A status SSPI refuses a Digest challenge or user name with, worded as the <c>-v</c> line curl 8.24.0's Schannel
/// build writes for it (measured on Windows, STD-563).
/// </summary>
/// <param name="VerboseLine">The line.</param>
internal sealed record SspiRefusal(string VerboseLine)
{
    private const string Prefix = "schannel: InitializeSecurityContext failed: ";

    /// <summary>No nonce, more than one, or a user name holding a control character.</summary>
    public static SspiRefusal InvalidToken { get; } = new(Prefix + "SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid");

    /// <summary>An <c>algorithm</c> or <c>qop</c> SSPI does not answer.</summary>
    public static SspiRefusal UnsupportedProtection { get; } = new(
        Prefix + "SEC_E_QOP_NOT_SUPPORTED (0x8009030a) - The per-message Quality of Protection is not supported by the security package");

    /// <summary>A challenge whose parameters cannot be split into <c>key=value</c> elements.</summary>
    public static SspiRefusal IllegalMessage { get; } = new(
        Prefix + "SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.");
}
