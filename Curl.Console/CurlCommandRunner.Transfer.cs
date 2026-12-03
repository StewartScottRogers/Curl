using Curl.Cli;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// One transfer, from its request lines to the choice of request body.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Performs one transfer, to the file <paramref name="transfer" /> names when it names one and to
    /// standard output otherwise.
    /// </summary>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme, after its warning lines.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="url">
    /// The URL to transfer; the <c>-G</c> / <c>--url-query</c> query is appended by
    /// <see cref="QueryUrl" /> before it is parsed.
    /// </param>
    /// <param name="uploadFile">
    /// The URL's <c>-T</c> file, or <see langword="null" /> when it uploads nothing. <c>-</c> and
    /// <c>.</c> upload standard input; any other is opened after the warning lines, and closed when
    /// the transfer ends.
    /// </param>
    /// <param name="transfer">
    /// The transfer, which names its output; the file is resolved by
    /// <see cref="ResolveOutputFile" />.
    /// </param>
    /// <param name="headerOutput">Where the <c>-D</c> header lines go, or <see langword="null" /> without <c>-D</c>.</param>
    /// <returns>
    /// The transfer's result; <see cref="NoCryptoEngines.LoadFailure" />'s failure, before any upload
    /// file is opened or the URL parsed, for an <c>--engine</c> off Windows; the
    /// <c>-F</c> body's build failure, with nothing transferred, when a form file cannot be opened;
    /// <see cref="CannotOpenUploadFileResult" />, with nothing transferred, when the <c>-T</c> file
    /// cannot be opened, after curl's <c>curl: cannot open</c> and try-help lines, which curl 8.21.0
    /// prints even under <c>-s</c> (measured 2026-09-27, BL-030).
    /// </returns>
    private async Task<TransferResult> TransferAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        string url,
        string? uploadFile,
        UrlTransfer transfer,
        Stream? headerOutput)
    {
        // curl switches standard output to binary mode as the transfer starts, so the transfer's
        // own --trace - lines already end in a bare line feed (measured, BL-546 Notes); under -B
        // it leaves standard output in text mode (BL-961 Notes).
        standardOutputSwitchedToBinary |= !options.UseAscii && !transfer.WritesToFile;
        if (!options.Silent)
        {
            if (FallsBackToDefaultRemoteName(options, url, transfer))
            {
                await WriteErrorLineAsync(RemoteFileName.NoRemoteNameWarning).ConfigureAwait(false);
            }

            await WriteErrorLinesAsync(dispatch.WarningLinesBeforeEachTransfer).ConfigureAwait(false);
            if (StandardInputAnyAuthUploadWarning.AppliesTo(options, uploadFile))
            {
                await WriteErrorLineAsync(StandardInputAnyAuthUploadWarning.Text).ConfigureAwait(false);
            }
        }

        await WriteCustomRequestLinesAsync(options, uploadFile).ConfigureAwait(false);
        Stream? etagWatchedHeaderOutput = Running.SaveEtag is { } saveEtag ? new EtagSaveStream(saveEtag, headerOutput, length => Running.EtagWriteFailureLength = length) : headerOutput;
        if (await transferPerformer.SetupFailureAsync(dispatch.Cookies, EasyOptionsFromCommandLine.TransferSettingsOf(options), runsOnWindows, WriteWrappedWarningAsync).ConfigureAwait(false) is { } setupFailure)
        {
            Running.EndedBeforeBeingPerformed = true;
            return setupFailure;
        }

        return await TransferOpeningUploadFileAsync(dispatch, options, url, uploadFile, transfer, etagWatchedHeaderOutput).ConfigureAwait(false);
    }

    /// <summary>
    /// Writes a warning's text to standard error as curl's <c>warnf</c> does: <c>Warning: </c> in front,
    /// wrapped at <c>terminalColumns</c> (<see cref="WarningLineWrapper.WrapText" />).
    /// </summary>
    /// <param name="text">The warning's text, without <c>Warning: </c>.</param>
    /// <returns>A task that completes when the lines are flushed.</returns>
    private Task WriteWrappedWarningAsync(string text) =>
        WriteErrorPiecesAsync(WarningLineWrapper.WrapText(text, terminalColumns));

    /// <summary>
    /// Writes curl 8.21.0's <c>customrequest_helper</c> lines (<c>src/tool_helpers.c</c>) before a
    /// transfer whose <c>-X</c> method is given: under <c>-v</c> or a <c>--trace</c> option, unless
    /// <c>-s</c> (curl 8.22.0, BL-2173), <c>Note: Unnecessary use of -X or --request, &lt;METHOD&gt; is already inferred.</c>
    /// when the method equals, ignoring case, the one <see cref="InferredRequestMethod" /> names;
    /// otherwise, when the method is <c>HEAD</c> in any case and <c>-s</c> was not given, the warning
    /// to use <c>-I</c> instead. Both wrap at <c>terminalColumns</c> (measured 2026-10-03, BL-1390).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="uploadFile">The URL's <c>-T</c> file, or <see langword="null" /> when it uploads nothing.</param>
    /// <returns>A task that completes when the lines, if any, are flushed.</returns>
    private async Task WriteCustomRequestLinesAsync(CommandLineOptions options, string? uploadFile)
    {
        if (options.RequestMethod is not { } method)
        {
            return;
        }

        string inferred = InferredRequestMethod(options, uploadFile);
        if (string.Equals(method, inferred, StringComparison.OrdinalIgnoreCase))
        {
            await (ToolNotes.AreWritten(options)
                ? WriteErrorPiecesAsync(WarningLineWrapper.WrapNoteText($"Unnecessary use of -X or --request, {inferred} is already inferred.", terminalColumns))
                : Task.CompletedTask)
                .ConfigureAwait(false);
        }
        else if (string.Equals(method, "HEAD", StringComparison.OrdinalIgnoreCase) && !options.Silent)
        {
            await WriteErrorPiecesAsync(WarningLineWrapper.WrapText(
                "Setting custom HTTP method to HEAD with -X/--request may not work the way you want. Consider using -I/--head instead.",
                terminalColumns)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// The method the options other than <c>-X</c> imply, as curl 8.21.0's <c>customrequest_helper</c>
    /// spells it: <c>HEAD</c> for <c>-I</c>; <c>POST</c> for <c>-F</c>, and for <c>-d</c> /
    /// <c>--json</c> without <c>-G</c>; <c>PUT</c> for <c>-T</c>; <c>GET</c> otherwise.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="uploadFile">The URL's <c>-T</c> file, or <see langword="null" /> when it uploads nothing.</param>
    /// <returns>The inferred method, upper case.</returns>
    private static string InferredRequestMethod(CommandLineOptions options, string? uploadFile) =>
        options.HttpMethodSelected switch
        {
            SelectedHttpMethod.Head => "HEAD",
            SelectedHttpMethod.MultipartFormPost => "POST",
            _ when options.PostData is not null && !options.DataInQuery => "POST",
            _ => uploadFile is null ? "GET" : "PUT",
        };
}
