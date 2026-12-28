namespace Curl.Cli;

/// <summary>
/// One transfer as <see cref="LibcurlSourceCode" /> writes it: its option group, its URL as the glob expanded
/// it, and what only the console learns about the transfer's files (BL-1177).
/// </summary>
/// <param name="Options">The transfer's option group.</param>
/// <param name="Url">The URL as the glob expanded it, before any scheme is guessed or <c>-T</c> file name appended.</param>
public sealed record LibcurlTransfer(CommandLineOptions Options, string Url)
{
    /// <summary>The transfer's <c>-T</c> file, <c>-</c> or <c>.</c> for standard input; <see langword="null" /> when it uploads nothing.</summary>
    public string? UploadFile { get; init; }

    /// <summary>The size of the <c>-T</c> file when it was opened; <see langword="null" /> for standard input or a file that cannot be opened.</summary>
    public long? UploadFileSize { get; init; }

    /// <summary>The <c>If-None-Match</c> lines <c>--etag-compare</c> added to the transfer's group so far, this transfer's last.</summary>
    public IReadOnlyList<string> IfNoneMatchHeaders { get; init; } = [];

    /// <summary>For <c>-C -</c>, the size of the output file the download resumes; <see langword="null" /> when it cannot be opened.</summary>
    public long? OutputFileSize { get; init; }

    /// <summary>The known-hosts file curl's tool sets whatever the URL's scheme: the <c>--knownhosts</c> file, one it found, or when none exists the default path; <see langword="null" /> under <c>-k</c>.</summary>
    public string? SshKnownHostsFile { get; init; }

    /// <summary>Whether <c>--skip-existing</c> skipped the transfer, which then is set up and not performed.</summary>
    public bool SkipsExistingOutputFile { get; init; }

    /// <summary>
    /// The key the <c>--httpsig-*</c> setup gave, read for a <c>--httpsig-key @file</c>, whose source line quotes it;
    /// <see langword="null" /> when the setup gave none.
    /// </summary>
    public string? HttpSignatureKeyText { get; init; }

    /// <summary>Where setting the transfer up failed, if it did.</summary>
    public LibcurlSetupFailure SetupFailure { get; init; }
}
