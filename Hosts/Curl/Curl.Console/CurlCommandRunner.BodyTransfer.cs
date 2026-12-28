using System.Diagnostics.CodeAnalysis;
using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using EasyTransferOptions = Curl.Api.Options.Behaviour.EasyTransferOptions;

namespace Curl.Console;

// A transfer with its request body, and what is written when it ends.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Gets where an <c>scp</c> or <c>sftp</c> transfer looks for its known-hosts file, from the runner's
    /// environment and <c>accountHomeDirectory</c> (BL-576).
    /// </summary>
    private SshKnownHostsFileSearch KnownHostsSearch => new(EnvironmentVariables, runsOnWindows, accountHomeDirectory);

    /// <summary>Gives the known-hosts file curl's tool uses when none was named: one it found, or else the default path.</summary>
    private string FindKnownHostsFileOrDefaultPath() => KnownHostsSearch.Find(ReadDataFile) ?? KnownHostsSearch.DefaultPath;

    /// <summary>
    /// Performs one checked transfer, sending <paramref name="formBody" /> when given, to the file
    /// <see cref="ResolveOutputFile" /> names when it names one, nowhere under <c>--out-null</c>
    /// (<see cref="Stream.Null" />, with the progress meter drawn as for a file) and to standard
    /// output otherwise, and writes the progress meter after it. The transfer goes through the proxy
    /// <see cref="TransferProxySelection" /> chooses, with the credentials
    /// <see cref="TransferCredentialLookup" /> chooses; when either fails, the transfer ends with its
    /// failure and nothing is sent (<see cref="TransferPerformer.TrySelectProxyAndCredentials" />).
    /// </summary>
    /// <param name="follower">Performs the transfer with the handler for its scheme, following redirects under <c>-L</c>.</param>
    /// <param name="dispatch">The run's dispatch, whose dispatcher says whether the URL's scheme is served and whose proxy selector chooses the transfer's proxy.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="url">The URL, with any <c>-G</c> / <c>--url-query</c> query.</param>
    /// <param name="transfer">The transfer, which names its output.</param>
    /// <param name="range">The parsed <c>-r</c> range, or <see langword="null" />.</param>
    /// <param name="headerOutput">Where the <c>-D</c> header lines go, or <see langword="null" /> without <c>-D</c>.</param>
    /// <param name="formBody">The <c>-F</c> body, or <see langword="null" /> without <c>-F</c>.</param>
    /// <param name="upload">The <c>-T</c> source, or <see langword="null" /> without <c>-T</c>.</param>
    /// <returns>
    /// The transfer's result; <see cref="CannotCreateDirectoryFailure" />, with nothing
    /// transferred, when a <c>--create-dirs</c> directory cannot be created; a success with
    /// nothing transferred when <c>--skip-existing</c> finds the output file already there
    /// (<see cref="SkipExistingOutputFileAsync" />). Both are decided before the proxy is chosen.
    /// </returns>
    private async Task<TransferResult> TransferWithBodyAsync(
        RedirectFollower follower,
        TransferDispatch dispatch,
        CommandLineOptions options,
        CurlUrl url,
        UrlTransfer transfer,
        ByteRange? range,
        Stream? headerOutput,
        HttpRequestBody? formBody,
        Stream? upload)
    {
        Running.UploadResumesFromUnknownOffset = options.ResumeFromOutputSize && upload is not null;
        EasyTransferOptions transferOptions = TransferOptionsOf(options, upload);
        string? outputFile = ResolveOutputFile(options, transfer, url);
        if (outputFile is not null
            && await CreateOutputDirectoriesOrSkipAsync(options, outputFile).ConfigureAwait(false) is { } unstarted)
        {
            return unstarted;
        }

        if (!TrySelectProxyAndCredentials(dispatch, options, url, transfer, out ProxyEndpoint? proxy, out TransferResult? proxyFailure))
        {
            NameOutputFileOfRefusedScheme(proxyFailure, outputFile);
            return ReferenceEquals(proxyFailure, TransferPerformer.ProxyNotBuiltInFailure) || RunEndingFailures.Contains(proxyFailure)
                ? proxyFailure
                : await RetryRefusalAsync(options, proxyFailure, () => TrySelectProxyAndCredentials(dispatch, options, url, transfer, out _, out _)).ConfigureAwait(false);
        }

        proxy = ToolConnectHeaderRule.ProxyForTransferOf(url, proxy);

        TransferPerformer.ResolveSshOptions(
            EasyOptionsFromCommandLine.TransferSettingsOf(options),
            EasyOptionsFromCommandLine.ProtocolOf(options).Ssh,
            url,
            Running,
            FindKnownHostsFileOrDefaultPath);

        if (outputFile is null)
        {
            bool toStandardOutput = !transfer.DiscardsBody;
            StartTransferProgress(options, options.ResumeFrom, toStandardOutput);
            TerminalBinaryOutputRefusingStream? terminalGuard = TerminalBinaryOutputGuardOf(options);
            AttemptUploadRewinder rewinder = new(upload, formBody);
            TransferAttemptPieces attempt = new(
                url,
                transferOptions,
                () => new EngineToolTransferOutputs(
                    RateLimited(options, url, toStandardOutput ? FlushedEachWriteUnderNoBuffer(options, InTextModeUnderUseAscii(options, GuardedStandardOutput(terminalGuard))) : Stream.Null),
                    headerOutput,
                    BodyHeaderStyles: toStandardOutput ? HeaderStylesFor(options, url) : null),
                _ =>
                {
                    rewinder.Rewind();
                    return AttemptInputsOf(options, url, range, options.ResumeFrom, formBody, upload, proxy);
                });
            TransferResult result = toStandardOutput
                ? await TransferToStandardOutputAsync(follower, options, attempt, terminalGuard).ConfigureAwait(false)
                : await FollowRetryingAsync(follower, options, attempt, options.ResumeFrom, null).ConfigureAwait(false);

            return await WriteProgressAndAbandonedRetryWarningAsync(options, await SaveKeptEtagAsync(options, result).ConfigureAwait(false), options.ResumeFrom, toStandardOutput)
                .ConfigureAwait(false);
        }

        long? resumeFrom = await ResolveResumeFromAsync(options, outputFile).ConfigureAwait(false);
        StartTransferProgress(options, resumeFrom, toStandardOutput: false);
        OutputFileTarget target = new(outputFile, TakesContentDispositionName(options, transfer));
        TransferResult fileResult = await TransferToOutputFileAsync(
                follower, options, url, target, range, resumeFrom, headerOutput, formBody, upload, proxy)
            .ConfigureAwait(false);

        return await WriteProgressAndAbandonedRetryWarningAsync(options, await SaveKeptEtagAsync(options, fileResult).ConfigureAwait(false), resumeFrom, toStandardOutput: false)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Writes the transfer's progress meter (<see cref="WriteProgressAsync" />), then the held
    /// <c>-o</c> open warning (<see cref="RunningTransferState.OutputFileOpenWarning" />). The warning
    /// <c>--retry</c> gave up its retries with is written later, by <see cref="ReportAsync" />, after the
    /// failure line (curl 8.24.0, test5031) and so after the meter's last line (test366, BL-2008 Notes).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="result">The transfer's result.</param>
    /// <param name="resumeFrom">The resolved <c>-C</c> offset, or <see langword="null" />.</param>
    /// <param name="toStandardOutput">Whether the body went to standard output.</param>
    /// <returns><see cref="WriteProgressAsync" />'s result.</returns>
    private async Task<TransferResult> WriteProgressAndAbandonedRetryWarningAsync(
        CommandLineOptions options,
        TransferResult result,
        long? resumeFrom,
        bool toStandardOutput)
    {
        TransferResult written = await WriteProgressAsync(options, result, resumeFrom, toStandardOutput).ConfigureAwait(false);
        if (Running.OutputFileOpenWarning is { } openWarning)
        {
            Running.OutputFileOpenWarning = null;
            await WriteErrorLineAsync(openWarning).ConfigureAwait(false);
        }

        return written;
    }

    /// <summary>
    /// Chooses the running transfer's proxy and credentials (<see cref="TransferPerformer.TrySelectProxyAndCredentials" />), or
    /// says why curl refuses the transfer before it connects.
    /// </summary>
    private bool TrySelectProxyAndCredentials(TransferDispatch dispatch, CommandLineOptions options, CurlUrl url, UrlTransfer transfer, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure) =>
        TransferPerformer.TrySelectProxyAndCredentials(
            dispatch, EasyOptionsFromCommandLine.TransferSettingsOf(options), EasyOptionsFromCommandLine.ProxyOf(options), EasyOptionsFromCommandLine.AuthenticationOf(options), url, Running, EventsBeforeConnecting(transfer), diagnosticLog, CredentialLookup, out proxy, out failure);
}
