using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// Ends an RTSP transfer with the exit code and message curl 8.21.0 gives the failure; the
/// handler turns it into a failed <see cref="TransferResult" />.
/// </summary>
/// <param name="exitCode">The exit code the transfer fails with.</param>
/// <param name="message">curl's message, without the <c>curl: (N) </c> prefix.</param>
internal sealed class RtspTransferException(CurlExitCode exitCode, string message) : Exception(message)
{
    /// <summary>Gets the exit code the transfer fails with.</summary>
    internal CurlExitCode ExitCode { get; } = exitCode;

    /// <summary>Gets or sets the status code of the reply head that was refused, or 0 when its status line was not accepted (STD-431).</summary>
    internal int StatusCode { get; set; }

    /// <summary>Gets or sets how many head bytes were received when the transfer failed, for <c>%{size_header}</c> (STD-438); 0 when none were counted.</summary>
    internal int HeaderLength { get; set; }

    /// <summary>Gets or sets the header lines accepted before the failure, for <c>%{num_headers}</c> (STD-651).</summary>
    internal IReadOnlyList<KeyValuePair<string, string>> HeaderLines { get; set; } = [];

    /// <summary>Gets or sets how many bytes the request that was answered took, for <c>%{size_request}</c> (BL-7018).</summary>
    internal int RequestSize { get; set; }

    /// <summary>
    /// Gets or sets the status line the parser refused, when the refusal is one the handler writes after its message as a
    /// reply header line - a line after an interim reply, as curl 8.24.0 does (STD-510); <see langword="null" /> for none.
    /// </summary>
    internal byte[]? RefusedLine { get; set; }
}
