namespace Curl.Cli;

/// <summary>
/// Where curl 8.22.0's tool stopped setting a transfer up, which is where the <c>--libcurl</c> source stops
/// (measured 2026-11-28, BL-6116 Notes).
/// </summary>
public enum LibcurlSetupFailure
{
    /// <summary>The transfer was set up: all its lines, its list of options and <c>curl_easy_perform</c> are written.</summary>
    None,

    /// <summary>
    /// The transfer ended before its first option was set, as for a <c>-D</c> file that cannot be opened:
    /// nothing of it is written.
    /// </summary>
    BeforeAnyOption,

    /// <summary>
    /// The <c>-F</c> form could not be built: the lines before its <c>curl_mime</c> calls are written, and
    /// nothing after them.
    /// </summary>
    FormNotBuilt,

    /// <summary>
    /// The <c>-T</c> file could not be opened: every option line is written, but no list of options and no
    /// <c>curl_easy_perform</c>.
    /// </summary>
    UploadFileNotOpened,

    /// <summary>
    /// The tool performs the transfer without having set it up, as for a transfer with no URL after a skipped
    /// <c>--etag-save</c> glob URL: only its <c>curl_easy_perform</c> is written (measured 2026-11-29, BL-6162).
    /// </summary>
    PerformedWithNoOptionSet,
}
