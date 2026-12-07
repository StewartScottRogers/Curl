namespace Curl.Protocol.Abstractions;

/// <summary>
/// Tells which <c>-v</c> line a failed Negotiate context reported is also the transfer's error
/// message. curl 8.23.0's SSPI build writes the line with <c>failf</c>
/// (<c>lib/vauth/spnego_sspi.c</c>), which fills the error buffer the tool prints as
/// <c>curl: (N) ...</c>; its GSS-API build writes it with <c>infof</c> through
/// <c>Curl_gss_log_error</c> (<c>lib/vauth/spnego_gssapi.c</c>), a <c>-v</c> line only, so
/// <c>-f</c> against a <c>401</c> ends <c>The requested URL returned error: 401</c> there
/// (measured with curl 8.18.0 on Linux, BL-6499).
/// </summary>
public static class NegotiateErrorBufferLine
{
    /// <summary>What curl's SSPI build writes, with <c>failf</c>, before the SSPI status of a failed context step.</summary>
    public const string SspiFailurePrefix = "InitializeSecurityContext failed: ";

    /// <summary>
    /// Gets the first of <paramref name="reportedLines" /> that curl writes with <c>failf</c>,
    /// the transfer's error message when the transfer fails.
    /// </summary>
    /// <param name="reportedLines">The <c>-v</c> lines an authenticator reported, in order.</param>
    /// <returns>The line, or <see langword="null" /> when every line is a <c>-v</c> line only.</returns>
    public static string? FirstOf(IReadOnlyList<string> reportedLines)
    {
        ArgumentNullException.ThrowIfNull(reportedLines);
        foreach (string line in reportedLines)
        {
            if (line.StartsWith(SspiFailurePrefix, StringComparison.Ordinal))
            {
                return line;
            }
        }

        return null;
    }
}
