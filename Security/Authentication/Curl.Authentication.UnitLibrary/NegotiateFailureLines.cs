using Curl.Protocol.Abstractions;

namespace Curl.Authentication;

/// <summary>
/// The <c>-v</c> line curl 8.21.0 writes when a Negotiate context makes no token (ADR-0231):
/// its SSPI build's <c>InitializeSecurityContext failed: ...</c> on Windows, its GSS-API
/// build's <c>gss_init_sec_context() failed: ...</c> elsewhere, each naming what the step
/// came to.
/// </summary>
internal static class NegotiateFailureLines
{
    /// <summary>What curl's SSPI build writes before the SSPI status's name.</summary>
    internal const string SspiPrefix = NegotiateErrorBufferLine.SspiFailurePrefix;

    /// <summary>What curl's GSS-API build writes before the GSS-API status's messages.</summary>
    internal const string GssApiPrefix = "gss_init_sec_context() failed: ";

    /// <summary>What curl 8.23.0's GSS-API build writes before MIT's minor message when it has no credential (measured, STD-452).</summary>
    internal const string GssApiNoCredentialsPrefix =
        "gss_acquire_cred() failed: No credentials were supplied, or the credentials were unavailable or inaccessible. ";

    /// <summary>How MIT's minor message starts when acquiring the credential failed, as every unusable cache's does.</summary>
    private const string UnusableCacheMessageStart = "No Kerberos credentials available";

    /// <summary>
    /// What <c>gss_init_sec_context</c> says of a cache with a principal and no credential: its major message, then
    /// MIT's minor one (curl 8.24.0, measured, BL-7525).
    /// </summary>
    internal const string GssApiEmptyCacheMessage =
        "No credentials were supplied, or the credentials were unavailable or inaccessible. Credential cache is empty";

    /// <summary>Gets the line for a step that came to <paramref name="status" />.</summary>
    /// <param name="status">What the step came to: a failure, not <see cref="SecurityContextStatus.ContinueNeeded" /> or <see cref="SecurityContextStatus.Completed" />.</param>
    /// <param name="wordsAsSspi"><see langword="true" /> for the SSPI build's wording, <see langword="false" /> for the GSS-API build's.</param>
    /// <param name="mechanismMessage">
    /// The mechanism's own words for the failure (<see cref="SecurityContextStep.MechanismMessage" />), which the
    /// GSS-API build's line carries; <see langword="null" /> for curl 8.18.0's wording of the status alone.
    /// </param>
    /// <returns>The line, without the <c>* </c> prefix.</returns>
    internal static string For(SecurityContextStatus status, bool wordsAsSspi, string? mechanismMessage = null) =>
        wordsAsSspi ? SspiPrefix + SspiStatusOf(status)
        : mechanismMessage is null ? GssApiPrefix + GssApiMessagesOf(status)
        : GssApiLineCarrying(status, mechanismMessage);

    /// <summary>
    /// Gets curl 8.23.0's GSS-API line with MIT's minor message (STD-452, measured): it acquires the default credential
    /// before it steps the context (<c>spnego_gssapi.c</c>), so a missing credential is <c>gss_acquire_cred</c>'s line,
    /// its major message then the minor, which starts <see cref="UnusableCacheMessageStart" />; any other failure is <c>gss_init_sec_context</c>'s, whose
    /// <c>GSS_S_FAILURE</c> major <c>Curl_gss_log_error</c> leaves out, so only the minor shows.
    /// </summary>
    private static string GssApiLineCarrying(SecurityContextStatus status, string mechanismMessage) =>
        (IsUnusableCache(status, mechanismMessage) ? GssApiNoCredentialsPrefix : GssApiPrefix) + mechanismMessage + ". ";

    private static bool IsUnusableCache(SecurityContextStatus status, string mechanismMessage) =>
        status == SecurityContextStatus.NoCredentials && mechanismMessage.StartsWith(UnusableCacheMessageStart, StringComparison.Ordinal);

    /// <summary>
    /// Gets the SSPI status as curl's <c>Curl_sspi_strerror</c> words it: its name, its code
    /// and Windows' message for it without the final full stop. <c>SEC_E_NO_CREDENTIALS</c> is
    /// measured (ADR-0176); the others are Windows' messages for the status each failure maps to.
    /// </summary>
    private static string SspiStatusOf(SecurityContextStatus status) => status switch
    {
        SecurityContextStatus.NoCredentials => "SEC_E_NO_CREDENTIALS (0x8009030e) - No credentials are available in the security package",
        SecurityContextStatus.NoMechanism => "SEC_E_SECPKG_NOT_FOUND (0x80090305) - The requested security package does not exist",
        SecurityContextStatus.Refused => "SEC_E_LOGON_DENIED (0x8009030c) - The logon attempt failed",
        _ => "SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid",
    };

    /// <summary>
    /// Gets the GSS-API major and minor messages as curl's <c>Curl_gss_log_error</c> words them,
    /// each followed by <c>. </c>. The no-credentials pair is measured from MIT Kerberos with
    /// curl 8.18.0 (ADR-0176); the others are MIT's major messages for the status each
    /// failure maps to.
    /// </summary>
    private static string GssApiMessagesOf(SecurityContextStatus status) => status switch
    {
        SecurityContextStatus.NoCredentials => "No credentials were supplied, or the credentials were unavailable or inaccessible. SPNEGO cannot find mechanisms to negotiate. ",
        SecurityContextStatus.NoMechanism => "An unsupported mechanism was requested. SPNEGO failed to negotiate a mechanism. ",
        SecurityContextStatus.Refused => "Unspecified GSS failure.  Minor code may provide more information. ",
        _ => "Invalid token was supplied. ",
    };
}
