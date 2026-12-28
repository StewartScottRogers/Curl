using Curl.Authentication;
using Curl.Cli;
using Curl.Core;
using Curl.Core.FileSystem;
using Curl.Core.Multipart;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using EasyMimeBody = Curl.Api.Options.Http.EasyMimeBody;

namespace Curl.Console;

// -F / --form.
internal sealed partial class CurlCommandRunner
{
    private readonly MultipartFormBodyBuilder formBodyBuilder = formBodyBuilder
        ?? new MultipartFormBodyBuilder(
            new PhysicalFileSystem(),
            CredentialEncoding.CommandLineText,
            MultipartBoundary.CreateRandom,
            standardInput)
        {
            SevenBitRefusalWaitsForSend = true,
            ReadFailureWaitsForSend = true,
            StandardInputIsFile = () => standardInput.CanSeek || StandardInputUploadStream.ProcessStandardInputSeeks(),
        };

    /// <summary>
    /// Builds and sends the <c>-F</c> parts <paramref name="mimePost" />: smtp and imap upload them as a MIME mail
    /// message that is the body itself, every other scheme as a form body beside any -T <paramref name="upload" />.
    /// </summary>
    private async Task<TransferResult> TransferWithFormAsync(
        RedirectFollower follower,
        TransferDispatch dispatch,
        CommandLineOptions options,
        CurlUrl transferUrl,
        UrlTransfer transfer,
        ByteRange? range,
        Stream? headerOutput,
        Stream? upload,
        EasyMimeBody mimePost)
    {
        bool mimeMessage = MailRequestOptionsMapping.SendsFormAsMimeMessage(transferUrl.Scheme);
        if (!mimeMessage && SendsFormElsewhereInParallel(options, transfer))
        {
            return await TransferWithBodyAsync(
                    follower, dispatch, options, transferUrl, transfer, range, headerOutput, EmptyFormBody, upload)
                .ConfigureAwait(false);
        }

        MultipartFormBuildResult form = await BuildFormAsync(options, mimePost, transferUrl.Scheme, mimeMessage).ConfigureAwait(false);
        if (!form.IsBuilt)
        {
            return FormSetupFailureOf(form.Failure, options, transfer);
        }

        await using (form.Body.Content.ConfigureAwait(false))
        {
            StreamBody sent = FormBodyToSend(options, form);
            return await TransferWithFormBodyAsync(
                    follower, dispatch, options, transferUrl, transfer, range, headerOutput, sent, upload, mimeMessage)
                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Sends a built <c>-F</c> body: as the upload itself when it is a MIME mail message, otherwise as the form body
    /// beside any <c>-T</c> <paramref name="upload" />, which a mail message does not send.
    /// </summary>
    private Task<TransferResult> TransferWithFormBodyAsync(
        RedirectFollower follower,
        TransferDispatch dispatch,
        CommandLineOptions options,
        CurlUrl transferUrl,
        UrlTransfer transfer,
        ByteRange? range,
        Stream? headerOutput,
        StreamBody formBody,
        Stream? upload,
        bool mimeMessage) =>
        mimeMessage
            ? TransferWithBodyAsync(follower, dispatch, options, transferUrl, transfer, range, headerOutput, null, formBody.Content)
            : TransferWithBodyAsync(follower, dispatch, options, transferUrl, transfer, range, headerOutput, formBody, upload);

    /// <summary>
    /// The body a <c>-Z</c> transfer sends when its option group's form went to a later transfer: no bytes and no
    /// <c>Content-Type</c>, as curl 8.22.0 sends <c>POST</c> with <c>Content-Length: 0</c> (CGR-175, ADR-0958).
    /// </summary>
    private static readonly BytesBody EmptyFormBody = new(ReadOnlyMemory<byte>.Empty, string.Empty);

    /// <summary>
    /// Whether this <c>-Z</c> transfer sends no form because its option group's form goes to the group's last URL:
    /// curl 8.22.0 sets one <c>curl_mime</c> on every handle it sets up and <c>CURLOPT_MIMEPOST</c> moves it to the
    /// newest, so only the last transfer set up sends it (CGR-175, ADR-0958).
    /// </summary>
    private bool SendsFormElsewhereInParallel(CommandLineOptions options, UrlTransfer transfer) =>
        parallelRun is not null && transfer.UrlIndex != options.Urls.Count - 1;

    /// <summary>
    /// The length of each option group's first <c>-F</c> body that read standard input, by group, which a later
    /// transfer of the group, whose <c>@-</c> part finds standard input drained, still declares.
    /// </summary>
    private readonly Dictionary<CommandLineOptions, long> standardInputFormLengths = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// The body a built form's transfer sends: the built one, or, when it reads standard input that an earlier
    /// transfer of its option group drained, one declared as long as that group's first that fails with exit 26
    /// <c>read error getting mime data</c> where the input would start, as curl 8.24.0 does (BL-7204, ADR-1901).
    /// </summary>
    private StreamBody FormBodyToSend(CommandLineOptions options, MultipartFormBuildResult form)
    {
        StreamBody body = form.Body!;
        if (form.StandardInputDataOffset is not { } offset)
        {
            return body;
        }

        long length = body.Length.GetValueOrDefault();
        return standardInputFormLengths.TryAdd(options, length) || length >= standardInputFormLengths[options]
            ? body
            : MultipartFormBodyBuilder.FailingWhereStandardInputRanOut(body, offset, standardInputFormLengths[options]);
    }

    /// <summary>
    /// Builds the <c>-F</c> parts: as the MIME mail message curl 8.21.0 uploads to an
    /// <c>smtp</c> or <c>imap</c> URL, headed by the <c>-H</c> headers, when
    /// <paramref name="mimeMessage" /> is set, otherwise as the HTTP form body (BL-1988).
    /// </summary>
    /// <param name="options">The parsed command line.</param>
    /// <param name="mimePost">The <c>-F</c> parts, as <see cref="EasyOptionsFromCommandLine.HttpOf" /> maps them.</param>
    /// <param name="scheme">The transfer URL's scheme, which picks the names' escaping.</param>
    /// <param name="mimeMessage">Whether the parts are a mail message rather than a form.</param>
    /// <param name="isSendingBuild">Whether the body is the one sent, which uses up the sizes taken before the trace file opened.</param>
    /// <returns>
    /// The body, or the failure that stops the transfer before it connects. A sending build takes the body
    /// <see cref="CloseOrKeepSetUpFormAsync" /> kept for the group, when there is one, and builds nothing. A build
    /// reads each file kept open from before the trace file opened instead of opening it
    /// (<see cref="TakeFormFileKeptFromTraceSizing" />).
    /// </returns>
    private async ValueTask<MultipartFormBuildResult> BuildFormAsync(CommandLineOptions options, EasyMimeBody mimePost, string scheme, bool mimeMessage, bool isSendingBuild = true)
    {
        // The sizes taken before the trace file opened belong to exactly one sending build, the first to ask
        // (BL-5784, BL-5800); the set-up build under -Z takes none (BL-5795).
        IReadOnlyDictionary<string, long>? fileSizesBeforeTrace = isSendingBuild ? Interlocked.Exchange(ref formFileSizesBeforeTrace, null) : null;
        if (isSendingBuild && formsKeptFromSetup.TryRemove((options, mimeMessage), out MultipartFormBuildResult? kept))
        {
            return kept;
        }

        return mimeMessage
                ? await formBodyBuilder.BuildMailMessageAsync(
                    MultipartFormPartMapping.FromMimeBody(mimePost),
                    MultipartFormPartMapping.NameEscapingOf(options.FormEscape, scheme),
                    options.Headers,
                    CancellationToken.None,
                    fileSizesBeforeTrace,
                    TakeFormFileKeptFromTraceSizing).ConfigureAwait(false)
                : await formBodyBuilder.BuildAsync(
                    MultipartFormPartMapping.FromMimeBody(mimePost),
                    MultipartFormPartMapping.NameEscapingOf(options.FormEscape, scheme),
                    MultipartFormPartMapping.RequestContentTypeOf(options.Headers),
                    CancellationToken.None,
                    fileSizesBeforeTrace,
                    TakeFormFileKeptFromTraceSizing).ConfigureAwait(false);
    }

    /// <summary>Gives the run-ending <see cref="CannotOpenUploadFileFailure" /> for a form part whose file cannot be opened.</summary>
    /// <param name="failure">The form builder's failure.</param>
    /// <returns>The run-ending failure for the open failure, else <paramref name="failure" />.</returns>
    private static TransferResult FormRunEndingFailureOf(TransferResult failure) =>
        failure.ExitCode == CurlExitCode.ReadError && failure.ErrorMessage == MultipartFormBodyBuilder.OpenFailedMessage ? CannotOpenUploadFileFailure : failure;

    private static bool IsRefusedFormEncoder(TransferResult failure) =>
        failure.ExitCode == CurlExitCode.BadFunctionArgument && failure.ErrorMessage == MultipartFormBodyBuilder.UnknownEncoderMessage;

    private static void NoteFormEncoderRefused(RunningTransferState running, CommandLineOptions options, UrlTransfer transfer)
    {
        running.OutputFileName = NamedOutputFileOf(options, transfer);
        running.FormEncoderRefused = true;
    }

    /// <summary>
    /// Turns a <c>-F</c> form whose file cannot be opened into <see cref="CannotOpenUploadFileFailure" />, which ends
    /// the run and leaves <c>%{conn_id}</c> and <c>%{xfer_id}</c> at -1 as for <c>-T</c> (STD-124, BL-5442).
    /// </summary>
    /// <param name="failure">The form builder's failure.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="transfer">The transfer.</param>
    /// <returns>The run-ending failure for a file that cannot be opened, else <paramref name="failure" />.</returns>
    private TransferResult FormSetupFailureOf(TransferResult failure, CommandLineOptions options, UrlTransfer transfer)
    {
        Running.EndedBeforeLibcurlWasSetUp = true;
        NoteLibcurlSetupFailure(LibcurlSetupFailure.FormNotBuilt);
        if (IsRefusedFormEncoder(failure))
        {
            NoteFormEncoderRefused(Running, options, transfer);
        }

        if (!ReferenceEquals(FormRunEndingFailureOf(failure), CannotOpenUploadFileFailure))
        {
            return failure;
        }

        NoteUploadFileCouldNotBeOpened(Running, options, transfer);
        return CannotOpenUploadFileFailure;
    }
}
