using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Core.Multipart;

/// <summary>
/// Turns the parts <c>-F</c>/<c>--form</c> and <c>--form-string</c> describe into the
/// <c>multipart/form-data</c> <see cref="StreamBody" /> curl 8.21.0 sends, byte for byte.
/// </summary>
/// <remarks>
/// <para>
/// Every file is opened through <see cref="IFileSystem" /> while building, so the body's
/// <c>Content-Length</c> is known before anything is sent and a file that cannot be opened
/// fails the transfer before a connection is made, as curl's <c>stat</c> of each file does; under
/// <see cref="ReadFailureWaitsForSend" /> a file that exists but does not open fails at the send instead.
/// The files are then streamed, not read into memory. A file whose stream cannot seek (a
/// pipe or a device) declares no length, so the body is sent chunked; a Windows named pipe is also
/// opened three times, as curl 8.24.0 opens it (ADR-1774). A file
/// that can seek declares its length, except a device such as <c>/dev/null</c> off Windows, which
/// declares none, as <see cref="SeekableFileLength" /> describes.
/// </para>
/// <para>
/// The layout is libcurl 8.21.0's <c>lib/mime.c</c>: each part is preceded by
/// <c>--&lt;boundary&gt;</c> CRLF (with a CRLF before it for all but the first), the last is
/// followed by CRLF <c>--&lt;boundary&gt;--</c> CRLF, and each part's headers are chosen by
/// <see cref="MultipartPartHeaders" />. Names, file names, headers and text values are
/// sent in the text encoding the builder is given. See ADR-0027.
/// </para>
/// <para>
/// A part's <see cref="MultipartFormPart.Encoder" /> encodes its body as <see cref="MultipartPartEncoder" />
/// describes. A file part is streamed whatever its encoder, encoded as it is sent, never held
/// in memory whole. A <c>7bit</c> file that can seek is also read through once while building,
/// so a byte above 127 or a failed read fails the body before a connection is made. One that
/// cannot seek (a pipe) is not read while building: a byte above 127 fails the read that reaches
/// it with a <see cref="RequestBodyReadFailedException" />, which fails the send with exit 26, as
/// curl meets it. See ADR-0041, ADR-0076 and ADR-0093.
/// </para>
/// <para>
/// A file part whose path is <see cref="MultipartFormPart.StandardInputPath" /> reads standard
/// input whole while building, as curl 8.21.0's <c>tool_formparse.c</c> buffers it, so the
/// body keeps its <c>Content-Length</c>. Standard input is read where it stands and never
/// closed; a second such part gets whatever the first left, which after a whole read is
/// nothing, as curl sends it when standard input is a pipe.
/// </para>
/// </remarks>
/// <param name="fileSystem">Opens the files of file parts.</param>
/// <param name="textEncoding">
/// How names, file names, headers and text values become bytes: the platform curl's, which is
/// the ANSI code page on Windows and UTF-8 on Linux and macOS, as ADR-0022 measured for
/// credentials and ADR-0027 for form fields.
/// </param>
/// <param name="createBoundary">
/// Makes each multipart's boundary, the outermost first and then each nested one in the
/// order it is reached; production passes <see cref="MultipartBoundary.CreateRandom" />.
/// </param>
/// <param name="standardInput">
/// The stream <c>@-</c> and <c>&lt;-</c> parts read, which the caller owns; <see langword="null" />
/// leaves such a part opening the path <c>-</c> through <paramref name="fileSystem" />, as it did
/// before standard input could be given.
/// </param>
/// <param name="isWindowsNamedPipe">
/// Whether a path names a named pipe that curl opens as it does on Windows, using up one server
/// instance per open; <see langword="null" /> takes the platform curl's rule,
/// <see cref="WindowsNamedPipePath.ForPlatform" />.
/// </param>
/// <param name="seekableFileLength">
/// The length a file that can seek declares, from its path and opened length, or
/// <see langword="null" /> for none, which sends the body chunked, as curl sends a device such as
/// <c>/dev/null</c> on Linux and macOS; <see langword="null" /> takes the platform curl's rule,
/// <see cref="SeekableFileLength.ForPlatform" />.
/// </param>
public sealed class MultipartFormBodyBuilder(
    IFileSystem fileSystem,
    Encoding textEncoding,
    Func<string> createBoundary,
    Stream? standardInput = null,
    Func<string, bool>? isWindowsNamedPipe = null,
    Func<string, long, long?>? seekableFileLength = null)
{
    private readonly Func<string, bool> isWindowsNamedPipe =
        isWindowsNamedPipe ?? WindowsNamedPipePath.ForPlatform(OperatingSystem.IsWindows());

    private readonly Func<string, long, long?> seekableFileLength =
        seekableFileLength ?? SeekableFileLength.ForPlatform(OperatingSystem.IsWindows());

    /// <summary>
    /// Gets a value indicating whether a <c>7bit</c> part's refusal of a byte above 127 waits for
    /// the send, as libcurl 8.22.0 meets it (the headers and the bytes before the refused one go out,
    /// then the read fails, CURLcode 26; measured, BL-3210 case 2), instead of failing the build
    /// before connecting as the curl tool does.
    /// </summary>
    public bool SevenBitRefusalWaitsForSend { get; init; }


    /// <summary>
    /// Gets a value indicating whether a file part whose file does not open fails when the send reaches it, with
    /// exit 26 and no message, after the connection is made and the bytes before it are sent, as libcurl 8.22.0
    /// reads a missing <c>curl_formadd</c> <c>CURLFORM_FILE</c> (CGR-262), instead of failing the build before
    /// connecting as the curl tool does.
    /// </summary>
    public bool MissingFileWaitsForSend { get; init; }

    /// <summary>
    /// Gets a value indicating whether a part whose file cannot be read fails when the send reaches it, after the head
    /// and the part's headers are sent, with exit 26 and <see cref="ReadFailedMessage" />, instead of failing the build
    /// before connecting. It covers a directory that is not sent empty (<see cref="SendsDirectoryEmpty" /> off, as on
    /// Windows), as curl 8.22.0 sends it (CGR-198), and a file that exists but does not open (unreadable, or locked by
    /// another process), whose size <c>stat</c> gives counts towards the body's length, as curl 8.24.0 sends it (BL-7043).
    /// </summary>
    public bool ReadFailureWaitsForSend { get; init; }

    /// <summary>
    /// Gets a value indicating whether a file part naming a directory is sent as a part with its
    /// file name and no data, the body's length unknown (chunked), as curl 8.18.0 on Linux sends
    /// <c>-F f=@dir</c> and exits 0 (measured, CGR-069, BL-3896), instead of failing with exit 26,
    /// <see cref="ReadFailedMessage" />, as curl 8.24.0 does on every platform (STD-474, BL-6882). Off by default.
    /// </summary>
    public bool SendsDirectoryEmpty { get; init; }

    /// <summary>
    /// Gets a value indicating whether a file the process may not read (<see cref="FileAccessStatus.AccessDenied" />) fails
    /// with exit 26 and <see cref="ReadFailedMessage" />, as curl 8.24.0 does off Windows (STD-474, BL-6882) where it opens
    /// the file and then fails the read, instead of <see cref="OpenFailedMessage" />. Defaults to the platform curl's:
    /// <see langword="true" /> off Windows.
    /// </summary>
    public bool UnreadableFileFailsTheRead { get; init; } = !OperatingSystem.IsWindows();

    /// <summary>
    /// Gets what tells whether standard input is a file, whose size <c>fstat</c> gives, rather than a pipe or a terminal. When it
    /// is and has data, a second part of a form that reads it declares the file's size like the first and fails when the
    /// send reaches its data, with exit 26 and <see cref="ReadFailedMessage" />, as curl 8.24.0 does (STD-637); a second
    /// part after a pipe is empty. By default standard input is not a file.
    /// </summary>
    public Func<bool> StandardInputIsFile { get; init; } = static () => false;

    /// <summary>The message curl 8.21.0 gives, with exit 26, for a form file it cannot open.</summary>
    public const string OpenFailedMessage = "Failed to open/read local data from file/application";

    /// <summary>The message curl 8.21.0 gives, with exit 26, for a form file that is a directory.</summary>
    public const string ReadFailedMessage = "read error getting mime data";

    /// <summary>The message curl gives when the read of a closed standard input aborts the transfer, with exit 42.</summary>
    public const string AbortedByCallbackMessage = "operation aborted by callback";

    /// <summary>The message curl 8.21.0 gives, with exit 43, for an <c>;encoder=</c> it does not know.</summary>
    public const string UnknownEncoderMessage = "A libcurl function was given a bad argument";

    /// <summary>
    /// The message curl 8.22.0 gives, with exit 43, for a CR or LF in a mail part's name or file
    /// name, or in any part's under <c>--form-escape</c>: <c>curl_easy_strerror(CURLE_BAD_FUNCTION_ARGUMENT)</c>.
    /// </summary>
    public const string LineBreakInNameMessage = "A libcurl function was given a bad argument";

    private const string FormDataDisposition = "form-data";

    /// <summary>Builds the body for <paramref name="parts" />.</summary>
    /// <param name="parts">The form's parts, in the order given on the command line.</param>
    /// <param name="cancellationToken">Cancels the file opens.</param>
    /// <returns>
    /// The body, with <c>Content-Type: multipart/form-data; boundary=&lt;boundary&gt;</c>; exit
    /// 26, <see cref="CurlExitCode.ReadError" />, when a file cannot be opened or read or a
    /// <c>7bit</c> part holds a byte above 127; or exit 43, <see cref="CurlExitCode.BadFunctionArgument" />,
    /// when a part names an encoder curl does not have. The first part to fail in order decides,
    /// except that a <c>7bit</c> refusal waits for every other part, as curl meets it only while sending.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="parts" /> is <see langword="null" />.</exception>
    public ValueTask<MultipartFormBuildResult> BuildAsync(
        IReadOnlyList<MultipartFormPart> parts,
        CancellationToken cancellationToken) =>
        BuildAsync(parts, MultipartNameEscaping.Percent, cancellationToken);

    /// <summary>
    /// Builds the body for <paramref name="parts" />, escaping every part's name and file name
    /// as <paramref name="nameEscaping" /> says: <see cref="MultipartNameEscaping.Backslash" /> under
    /// <c>--form-escape</c>, otherwise curl's default <see cref="MultipartNameEscaping.Percent" />.
    /// </summary>
    /// <param name="parts">The form's parts, in the order given on the command line.</param>
    /// <param name="nameEscaping">How names and file names are escaped in <c>Content-Disposition</c>.</param>
    /// <param name="cancellationToken">Cancels the file opens.</param>
    /// <returns>The body or the failure, as <see cref="BuildAsync(IReadOnlyList{MultipartFormPart}, CancellationToken)" /> gives them.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="parts" /> is <see langword="null" />.</exception>
    public ValueTask<MultipartFormBuildResult> BuildAsync(
        IReadOnlyList<MultipartFormPart> parts,
        MultipartNameEscaping nameEscaping,
        CancellationToken cancellationToken) =>
        BuildAsync(parts, nameEscaping, null, cancellationToken);

    /// <summary>
    /// Builds the body for <paramref name="parts" /> as the overload without
    /// <paramref name="requestContentType" /> does, except that the parts' disposition follows
    /// the request's <c>Content-Type</c> as libcurl 8.21.0's <c>Curl_mime_prepare_headers</c>
    /// chooses it: <c>form-data</c> when <paramref name="requestContentType" /> is
    /// <see langword="null" /> or <c>multipart/form-data</c>, otherwise each named part falls back
    /// to <c>attachment</c> (upstream test 277, BL-1972).
    /// </summary>
    /// <param name="parts">The form's parts, in the order given on the command line.</param>
    /// <param name="nameEscaping">How names and file names are escaped in <c>Content-Disposition</c>.</param>
    /// <param name="requestContentType">
    /// The value of the first <c>-H</c> header naming <c>Content-Type</c>, empty for
    /// <c>-H "Content-Type:"</c>; <see langword="null" /> when no <c>-H</c> header names it.
    /// </param>
    /// <param name="cancellationToken">Cancels the file opens.</param>
    /// <param name="fileSizesBeforeTrace">The sizes form files had before the run's trace file opened, by path: a file now smaller than its entry is declared at the entry's size, so the send reads it short and fails with exit 26, as curl 8.22.0 sizes a part before its first trace event truncates a file the trace names (AF-0982); <see langword="null" /> for none.</param>
    /// <param name="takeFileOpenedBeforeTrace">Gives the open of a form file made before the run's trace file opened and not yet used, by path, which the part then reads and closes instead of opening the file, as a named pipe must be opened once (BL-6184); it gives <see langword="null" /> for a path with none, and is itself <see langword="null" /> when no file was kept open.</param>
    /// <returns>The body or the failure, as <see cref="BuildAsync(IReadOnlyList{MultipartFormPart}, CancellationToken)" /> gives them.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="parts" /> is <see langword="null" />.</exception>
    public async ValueTask<MultipartFormBuildResult> BuildAsync(
        IReadOnlyList<MultipartFormPart> parts,
        MultipartNameEscaping nameEscaping,
        string? requestContentType,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<string, long>? fileSizesBeforeTrace = null,
        Func<string, FileOpenResult?>? takeFileOpenedBeforeTrace = null)
    {
        ArgumentNullException.ThrowIfNull(parts);

        string? disposition = requestContentType is null || MultipartPartHeaders.IsContentType(requestContentType, "multipart/form-data")
            ? FormDataDisposition
            : null;
        FilesBeforeTrace beforeTrace = new(fileSizesBeforeTrace, takeFileOpenedBeforeTrace);
        return await BuildBodyAsync(parts, "multipart/form-data", null, disposition, nameEscaping, false, beforeTrace, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Builds the MIME mail message curl 8.21.0 sends for <c>-F</c> parts to an <c>smtp://</c> or
    /// <c>imap://</c> URL, as libcurl's <c>MIMESTRATEGY_MAIL</c> lays it out (measured, BL-1988):
    /// <c>Content-Type: multipart/mixed; boundary=&lt;boundary&gt;</c>, <c>Mime-Version: 1.0</c>
    /// and <paramref name="messageHeaders" /> head the message, where a <c>Content-Type</c> or
    /// <c>Mime-Version</c> header among them replaces the default as
    /// <see cref="MultipartMailMessageHeaders" /> describes; a part falls back to
    /// <c>attachment</c> only for a name or a file name, a default <c>text/plain</c> goes
    /// unlabelled, a labelled part without an encoder is <c>Content-Transfer-Encoding: 8bit</c>,
    /// and a <c>7bit</c> file is never read ahead, so a byte above 127 fails the read that
    /// reaches it while the message is sent, as curl meets it after <c>DATA</c>.
    /// </summary>
    /// <param name="parts">The message's parts, in the order given on the command line.</param>
    /// <param name="nameEscaping">How names and file names are escaped in <c>Content-Disposition</c>.</param>
    /// <param name="messageHeaders">The <c>-H</c> headers, sent as given except a <c>Content-Type</c>, as <see cref="MultipartMailMessageHeaders" /> describes.</param>
    /// <param name="cancellationToken">Cancels the file opens.</param>
    /// <param name="fileSizesBeforeTrace">The sizes form files had before the run's trace file opened, by path, as <see cref="BuildAsync(IReadOnlyList{MultipartFormPart}, MultipartNameEscaping, string?, CancellationToken, IReadOnlyDictionary{string, long}?, Func{string, FileOpenResult?}?)" /> takes them; <see langword="null" /> for none.</param>
    /// <param name="takeFileOpenedBeforeTrace">Gives the open of a message file made before the run's trace file opened, as that overload takes it; <see langword="null" /> when no file was kept open.</param>
    /// <returns>
    /// The message, its headers included, with its <c>Content-Type</c> and boundary; or the
    /// failure, as <see cref="BuildAsync(IReadOnlyList{MultipartFormPart}, CancellationToken)" /> gives it.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="parts" /> or <paramref name="messageHeaders" /> is <see langword="null" />.</exception>
    public ValueTask<MultipartFormBuildResult> BuildMailMessageAsync(
        IReadOnlyList<MultipartFormPart> parts,
        MultipartNameEscaping nameEscaping,
        IReadOnlyList<string> messageHeaders,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<string, long>? fileSizesBeforeTrace = null,
        Func<string, FileOpenResult?>? takeFileOpenedBeforeTrace = null)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(messageHeaders);
        FilesBeforeTrace beforeTrace = new(fileSizesBeforeTrace, takeFileOpenedBeforeTrace);
        string contentType = MultipartMailMessageHeaders.ContentTypeOf(messageHeaders);
        string? disposition = MultipartPartHeaders.IsContentType(contentType, "multipart/form-data") ? FormDataDisposition : null;
        return BuildBodyAsync(parts, contentType, messageHeaders, disposition, nameEscaping, true, beforeTrace, cancellationToken);
    }

    /// <summary>
    /// Builds the multipart body of <paramref name="parts" /> as <paramref name="contentType" />,
    /// preceded, for a mail message, by its message headers.
    /// </summary>
    private async ValueTask<MultipartFormBuildResult> BuildBodyAsync(
        IReadOnlyList<MultipartFormPart> parts,
        string contentType,
        IReadOnlyList<string>? messageHeaders,
        string? disposition,
        MultipartNameEscaping nameEscaping,
        bool forMail,
        FilesBeforeTrace beforeTrace,
        CancellationToken cancellationToken)
    {
        using MultipartBodySegments segments = new(textEncoding);
        string boundary = createBoundary();
        string labelledContentType = $"{contentType}; boundary={boundary}";
        if (messageHeaders is not null)
        {
            segments.AddText(MultipartMailMessageHeaders.Format(labelledContentType, messageHeaders));
        }

        TransferResult? failure = await AddPartsAsync(segments, parts, boundary, disposition, nameEscaping, forMail, beforeTrace, cancellationToken)
            .ConfigureAwait(false);
        if (failure is not null)
        {
            return new MultipartFormBuildResult(null, failure);
        }

        if (segments.HoldsRefusedData)
        {
            return new MultipartFormBuildResult(null, TransferResult.Failure(CurlExitCode.ReadError, ReadFailedMessage));
        }

        // A mail message of unknown size, as a quoted-printable part makes it, cannot seek, so
        // SMTP sends no SIZE= and IMAP refuses to APPEND it, as curl 8.21.0 does (BL-2025).
        Stream content = segments.ToStream(allowsSeeking: !forMail || segments.Length is not null);
        StreamBody body = new(content, segments.Length, labelledContentType) { IsContentAtHand = segments.IsAtHand };
        return new MultipartFormBuildResult(body, null) { StandardInputDataOffset = segments.StandardInputDataOffset };
    }

    private async ValueTask<TransferResult?> AddPartsAsync(
        MultipartBodySegments segments,
        IReadOnlyList<MultipartFormPart> parts,
        string boundary,
        string? disposition,
        MultipartNameEscaping nameEscaping,
        bool forMail,
        FilesBeforeTrace beforeTrace,
        CancellationToken cancellationToken)
    {
        string lineBefore = string.Empty;
        foreach (MultipartFormPart part in parts)
        {
            segments.AddText($"{lineBefore}--{boundary}\r\n");
            TransferResult? failure = RefuseLineBreakInName(part, nameEscaping, forMail)
                ?? await AddPartAsync(segments, part, disposition, nameEscaping, forMail, beforeTrace, cancellationToken).ConfigureAwait(false);
            if (failure is not null)
            {
                return failure;
            }

            lineBefore = "\r\n";
        }

        segments.AddText($"{lineBefore}--{boundary}--\r\n");
        return null;
    }

    private async ValueTask<TransferResult?> AddPartAsync(
        MultipartBodySegments segments,
        MultipartFormPart part,
        string? disposition,
        MultipartNameEscaping nameEscaping,
        bool forMail,
        FilesBeforeTrace beforeTrace,
        CancellationToken cancellationToken)
    {
        if (part.Kind == MultipartFormPartKind.Multipart)
        {
            // An encoder libcurl does not have is ignored here, as it always was for a nested multipart.
            return await AddMultipartPartAsync(segments, part, disposition, nameEscaping, forMail, part.Encoder is null ? null : MultipartPartEncoder.Find(part.Encoder), beforeTrace, cancellationToken).ConfigureAwait(false);
        }

        if (!TryFindEncoder(part.Encoder, out MultipartPartEncoder? encoder))
        {
            return TransferResult.Failure(CurlExitCode.BadFunctionArgument, UnknownEncoderMessage);
        }

        if (!ReadsAFile(part))
        {
            AddPartWithoutFile(segments, part, disposition, nameEscaping, forMail, encoder);
            return null;
        }

        return await AddFilePartAsync(segments, part, disposition, nameEscaping, forMail, encoder, beforeTrace, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Adds a part with subparts: its headers, then the nested multipart block, which a part given an
    /// encoder through libcurl has encoded whole, headers and boundaries included, under
    /// <c>Content-Transfer-Encoding</c> (measured against libcurl 8.22.0, BL-3213).
    /// </summary>
    private async ValueTask<TransferResult?> AddMultipartPartAsync(
        MultipartBodySegments segments,
        MultipartFormPart part,
        string? disposition,
        MultipartNameEscaping nameEscaping,
        bool forMail,
        MultipartPartEncoder? encoder,
        FilesBeforeTrace beforeTrace,
        CancellationToken cancellationToken)
    {
        string boundary = createBoundary();
        segments.AddText(MultipartPartHeaders.Format(part, disposition, boundary, encoder?.Name, nameEscaping, forMail, out string? contentType));
        string? partsDisposition = MultipartPartHeaders.IsContentType(contentType, "multipart/form-data") ? FormDataDisposition : null;
        if (encoder is null || encoder.PassesDataThrough)
        {
            return await AddPartsAsync(segments, part.Parts, boundary, partsDisposition, nameEscaping, forMail, beforeTrace, cancellationToken).ConfigureAwait(false);
        }

        return await AddEncodedPartsAsync(segments, part.Parts, boundary, partsDisposition, nameEscaping, forMail, encoder, beforeTrace, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Adds the nested multipart block of <paramref name="parts" />, built whole and encoded as it is sent.</summary>
    private async ValueTask<TransferResult?> AddEncodedPartsAsync(
        MultipartBodySegments segments,
        IReadOnlyList<MultipartFormPart> parts,
        string boundary,
        string? disposition,
        MultipartNameEscaping nameEscaping,
        bool forMail,
        MultipartPartEncoder encoder,
        FilesBeforeTrace beforeTrace,
        CancellationToken cancellationToken)
    {
        MultipartBodySegments nested = new(textEncoding);
        TransferResult? failure = await AddPartsAsync(nested, parts, boundary, disposition, nameEscaping, forMail, beforeTrace, cancellationToken).ConfigureAwait(false);
        if (failure is not null)
        {
            nested.Dispose();
            return failure;
        }

        if (nested.HoldsRefusedData)
        {
            segments.AddRefusedData();
        }

        if (!nested.IsAtHand)
        {
            segments.MarkNotAtHand();
        }

        ConcatenatedReadStream block = nested.ToStream();
        segments.AddStream(encoder.EncodeWhileReading(block, nested.Length), encoder.EncodedLength(nested.Length));
        return null;
    }
    /// <summary>
    /// Gives exit 43 for a part whose name or file name holds a CR or LF that its escaping cannot
    /// write, as <see cref="MultipartPartHeaders.RefusesLineBreakInName" /> tells; otherwise <see langword="null" />.
    /// </summary>
    private static TransferResult? RefuseLineBreakInName(MultipartFormPart part, MultipartNameEscaping nameEscaping, bool forMail) =>
        MultipartPartHeaders.RefusesLineBreakInName(part, nameEscaping, forMail)
            ? TransferResult.Failure(CurlExitCode.BadFunctionArgument, LineBreakInNameMessage)
            : null;

    /// <summary>Whether <paramref name="part" /> is a <see cref="MultipartFormPartKind.FileUpload" /> or <see cref="MultipartFormPartKind.FileContent" /> part.</summary>
    private static bool ReadsAFile(MultipartFormPart part) =>
        part.Kind is MultipartFormPartKind.FileUpload or MultipartFormPartKind.FileContent;

    /// <summary>Finds the encoder <paramref name="name" /> names; no name finds no encoder, which is not a failure.</summary>
    private static bool TryFindEncoder(string? name, out MultipartPartEncoder? encoder)
    {
        encoder = name is null ? null : MultipartPartEncoder.Find(name);
        return name is null || encoder is not null;
    }

    /// <summary>Adds a file part, read from standard input when its path is <c>-</c> and there is one, otherwise opened.</summary>
    private ValueTask<TransferResult?> AddFilePartAsync(
        MultipartBodySegments segments,
        MultipartFormPart part,
        string? disposition,
        MultipartNameEscaping nameEscaping,
        bool forMail,
        MultipartPartEncoder? encoder,
        FilesBeforeTrace beforeTrace,
        CancellationToken cancellationToken) =>
        part.ReadsStandardInput && standardInput is not null
            ? AddStandardInputPartAsync(segments, part, disposition, nameEscaping, forMail, encoder, standardInput, cancellationToken)
            : AddOpenedFilePartAsync(segments, part, disposition, nameEscaping, forMail, encoder, beforeTrace, cancellationToken);

    /// <summary>What a build is given of the form files as they were before the run's trace file opened.</summary>
    private readonly struct FilesBeforeTrace(
        IReadOnlyDictionary<string, long>? sizes,
        Func<string, FileOpenResult?>? takeOpened)
    {
        /// <summary>Gives the open kept of <paramref name="path" />, or opens the file when none is kept.</summary>
        public ValueTask<FileOpenResult> OpenAsync(IFileSystem fileSystem, string path, CancellationToken cancellationToken) =>
            takeOpened?.Invoke(path) is { } kept ? ValueTask.FromResult(kept) : fileSystem.OpenForReadAsync(path, cancellationToken);

        /// <summary>The larger of the size <paramref name="path" /> had before the trace file opened and <paramref name="openedLength" />.</summary>
        public long SizeOf(string path, long openedLength) =>
            sizes is not null && sizes.TryGetValue(path, out long sized) && sized > openedLength
                ? sized
                : openedLength;
    }

    private async ValueTask<TransferResult?> AddOpenedFilePartAsync(
        MultipartBodySegments segments,
        MultipartFormPart part,
        string? disposition,
        MultipartNameEscaping nameEscaping,
        bool forMail,
        MultipartPartEncoder? encoder,
        FilesBeforeTrace beforeTrace,
        CancellationToken cancellationToken)
    {
        FileOpenResult opened = await beforeTrace.OpenAsync(fileSystem, part.Content, cancellationToken).ConfigureAwait(false);
        if (!opened.IsOpen)
        {
            return await AddUnopenedFilePartAsync(segments, part, opened.Status, disposition, nameEscaping, forMail, encoder, cancellationToken)
                .ConfigureAwait(false);
        }

        Stream content = opened.Content!;
        if (!content.CanSeek && isWindowsNamedPipe(part.Content))
        {
            return await AddNamedPipePartAsync(segments, part, content, disposition, nameEscaping, forMail, encoder, cancellationToken)
                .ConfigureAwait(false);
        }

        segments.AddText(MultipartPartHeaders.Format(part, disposition, null, encoder?.Name, nameEscaping, forMail, out _));
        long? length = content.CanSeek ? seekableFileLength(part.Content, beforeTrace.SizeOf(part.Content, opened.Length)) : null;
        return await AddFileDataAsync(segments, content, length, encoder, forMail, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Opens a Windows named pipe as curl 8.24.0 does (ADR-1774): the open given, which is curl's <c>stat</c>, is closed,
    /// a second sees that the pipe opens and is closed, and a third is sent, chunked. A second open that fails refuses the
    /// part before connecting; a third that fails is a read error.
    /// </summary>
    private async ValueTask<TransferResult?> AddNamedPipePartAsync(
        MultipartBodySegments segments,
        MultipartFormPart part,
        Stream sizingOpen,
        string? disposition,
        MultipartNameEscaping nameEscaping,
        bool forMail,
        MultipartPartEncoder? encoder,
        CancellationToken cancellationToken)
    {
        await sizingOpen.DisposeAsync().ConfigureAwait(false);
        FileOpenResult check = await fileSystem.OpenForReadAsync(part.Content, cancellationToken).ConfigureAwait(false);
        if (!check.IsOpen)
        {
            return MissingFileFailure(segments, part, disposition, nameEscaping, forMail, encoder);
        }

        await check.Content!.DisposeAsync().ConfigureAwait(false);
        FileOpenResult read = await fileSystem.OpenForReadAsync(part.Content, cancellationToken).ConfigureAwait(false);
        if (!read.IsOpen)
        {
            return ReadErrorFailure(segments, part, disposition, nameEscaping, forMail, encoder);
        }

        segments.AddText(MultipartPartHeaders.Format(part, disposition, null, encoder?.Name, nameEscaping, forMail, out _));
        segments.MarkNotAtHand();
        return await AddFileDataAsync(segments, new FillingPipeReadStream(read.Content!), null, encoder, forMail, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Handles a file that did not open: a directory under <see cref="SendsDirectoryEmpty" /> is sent with its file
    /// name and no data, its length unknown, as <c>fopen</c> opens a directory off Windows and its first read gives
    /// nothing (CGR-069); any other file is left to <see cref="OpenFailure" />.
    /// </summary>
    private ValueTask<TransferResult?> AddUnopenedFilePartAsync(
        MultipartBodySegments segments,
        MultipartFormPart part,
        FileAccessStatus status,
        string? disposition,
        MultipartNameEscaping nameEscaping,
        bool forMail,
        MultipartPartEncoder? encoder,
        CancellationToken cancellationToken)
    {
        if (status != FileAccessStatus.IsDirectory || !SendsDirectoryEmpty)
        {
            return ValueTask.FromResult(OpenFailure(segments, part, status, disposition, nameEscaping, forMail, encoder));
        }

        segments.AddText(MultipartPartHeaders.Format(part, disposition, null, encoder?.Name, nameEscaping, forMail, out _));
        return AddFileDataAsync(segments, Stream.Null, null, encoder, forMail, cancellationToken);
    }

    /// <summary>
    /// Handles a file that did not open: a part that may be sent empty (not a directory) adds an empty text part with no
    /// file name and fails nothing, as libcurl 8.22.0 sends a missing <c>curl_mime_filedata</c> file (BL-3211); any
    /// other part fails with exit 26.
    /// </summary>
    private TransferResult? OpenFailure(
        MultipartBodySegments segments,
        MultipartFormPart part,
        FileAccessStatus status,
        string? disposition,
        MultipartNameEscaping nameEscaping,
        bool forMail,
        MultipartPartEncoder? encoder)
    {
        if (ReadFailureWaitsForSend && UnopenedFileLength.OfExistingFile(part.Content) is { } length)
        {
            AddFailingFilePart(segments, part, disposition, nameEscaping, forMail, encoder, length);
            return null;
        }

        if (IsReadError(status))
        {
            return ReadErrorFailure(segments, part, disposition, nameEscaping, forMail, encoder);
        }

        if (!part.SendsEmptyWhenMissing)
        {
            return MissingFileFailure(segments, part, disposition, nameEscaping, forMail, encoder);
        }

        AddPartHead(segments, part with { Kind = MultipartFormPartKind.Text, FileName = null }, disposition, nameEscaping, forMail, encoder);
        AddData(segments, [], encoder, forMail);
        return null;
    }

    /// <summary>Whether a file that did not open with <paramref name="status" /> is a read error: a directory, or an unreadable file when that fails the read.</summary>
    private bool IsReadError(FileAccessStatus status) =>
        status == FileAccessStatus.IsDirectory || (status == FileAccessStatus.AccessDenied && UnreadableFileFailsTheRead);

    /// <summary>
    /// A directory or unreadable file: exit 26 "read error getting mime data" before anything is sent, or under
    /// <see cref="ReadFailureWaitsForSend" /> the part's head followed by a read that fails.
    /// </summary>
    private TransferResult? ReadErrorFailure(
        MultipartBodySegments segments,
        MultipartFormPart part,
        string? disposition,
        MultipartNameEscaping nameEscaping,
        bool forMail,
        MultipartPartEncoder? encoder)
    {
        if (!ReadFailureWaitsForSend)
        {
            return TransferResult.Failure(CurlExitCode.ReadError, ReadFailedMessage);
        }

        AddFailingFilePart(segments, part, disposition, nameEscaping, forMail, encoder, null);
        return null;
    }

    /// <summary>
    /// Adds the head of <paramref name="part" /> and, for its data, a read that fails with <see cref="ReadFailedMessage" />,
    /// counting a file of <paramref name="length" /> bytes, encoded, towards the body's length.
    /// </summary>
    private static void AddFailingFilePart(
        MultipartBodySegments segments,
        MultipartFormPart part,
        string? disposition,
        MultipartNameEscaping nameEscaping,
        bool forMail,
        MultipartPartEncoder? encoder,
        long? length)
    {
        AddPartHead(segments, part, disposition, nameEscaping, forMail, encoder);
        segments.AddStream(new FailingReadStream(), encoder is null ? length : encoder.EncodedLength(length));
    }

    /// <summary>Adds the head (boundary, disposition and content headers) of <paramref name="part" /> as text.</summary>
    private static void AddPartHead(
        MultipartBodySegments segments,
        MultipartFormPart part,
        string? disposition,
        MultipartNameEscaping nameEscaping,
        bool forMail,
        MultipartPartEncoder? encoder) =>
        segments.AddText(MultipartPartHeaders.Format(part, disposition, null, encoder?.Name, nameEscaping, forMail, out _));

    /// <summary>
    /// A missing file that may not be sent empty: exit 26 before anything is sent, or under
    /// <see cref="MissingFileWaitsForSend" /> the part's head followed by a read that fails with exit 26 and no message.
    /// </summary>
    private TransferResult? MissingFileFailure(
        MultipartBodySegments segments,
        MultipartFormPart part,
        string? disposition,
        MultipartNameEscaping nameEscaping,
        bool forMail,
        MultipartPartEncoder? encoder)
    {
        if (!MissingFileWaitsForSend)
        {
            return TransferResult.Failure(CurlExitCode.ReadError, OpenFailedMessage);
        }

        AddPartHead(segments, part, disposition, nameEscaping, forMail, encoder);
        segments.AddStream(new UnreadableFileStream(), null);
        return null;
    }

    /// <summary>
    /// Streams <paramref name="content" />, encoded as it is sent when its encoder encodes; a
    /// <c>7bit</c> file that can seek back is checked first, and one that cannot is refused
    /// only when the send reaches the refused byte.
    /// </summary>
    private ValueTask<TransferResult?> AddFileDataAsync(
        MultipartBodySegments segments,
        Stream content,
        long? length,
        MultipartPartEncoder? encoder,
        bool forMail,
        CancellationToken cancellationToken)
    {
        if (encoder is null || encoder.PassesDataThrough)
        {
            segments.AddFileStream(content, length);
            return ValueTask.FromResult<TransferResult?>(null);
        }

        if (RefusesBeforeSending(encoder, content, forMail))
        {
            return AddCheckedFileAsync(segments, content, length, encoder, cancellationToken);
        }

        segments.AddStream(encoder.EncodeWhileReading(content, length), encoder.EncodedLength(length));
        return ValueTask.FromResult<TransferResult?>(null);
    }

    /// <summary>Whether <paramref name="encoder" />'s refusal of <paramref name="content" /> is found by reading it through before the send.</summary>
    private bool RefusesBeforeSending(MultipartPartEncoder encoder, Stream content, bool forMail) =>
        encoder.CanRefuseData && content.CanSeek && !forMail && !SevenBitRefusalWaitsForSend;

    /// <summary>
    /// Reads <paramref name="content" /> through its encoder once, keeping nothing, then adds it
    /// to be encoded again as it is sent; refused data waits to fail the body, and a failed read
    /// fails it now.
    /// </summary>
    private static async ValueTask<TransferResult?> AddCheckedFileAsync(
        MultipartBodySegments segments,
        Stream content,
        long? length,
        MultipartPartEncoder encoder,
        CancellationToken cancellationToken)
    {
        // The segments own the stream from here, so a body that fails closes it with the rest.
        EncodedReadStream encoded = encoder.EncodeWhileReading(content, length);
        segments.AddStream(encoded, encoder.EncodedLength(length));
        try
        {
            await encoded.CopyToAsync(Stream.Null, cancellationToken).ConfigureAwait(false);
            encoded.Position = 0;
            return null;
        }
        catch (RequestBodyReadFailedException)
        {
            segments.AddRefusedData();
            return null;
        }
        catch (IOException)
        {
            return TransferResult.Failure(CurlExitCode.ReadError, ReadFailedMessage);
        }
    }

    /// <summary>
    /// Reads <paramref name="input" /> whole and adds it, encoded when the part names an encoder;
    /// a <see cref="ClosedStandardInputStream" /> instead adds the part's headers and then a read
    /// that aborts the transfer, as curl 8.22.0's tool sends the part head chunked and ends with
    /// exit 42 when its <c>fread</c> on a closed <c>stdin</c> fails (CGR-110, ADR-0967). A part after one that read a
    /// file adds its headers and then a read that fails, as <see cref="StandardInputIsFile" /> says.
    /// </summary>
    private async ValueTask<TransferResult?> AddStandardInputPartAsync(
        MultipartBodySegments segments,
        MultipartFormPart part,
        string? disposition,
        MultipartNameEscaping nameEscaping,
        bool forMail,
        MultipartPartEncoder? encoder,
        Stream input,
        CancellationToken cancellationToken)
    {
        segments.MarkNotAtHand();
        string head = MultipartPartHeaders.Format(part, disposition, null, encoder?.Name, nameEscaping, forMail, out _);
        if (input is ClosedStandardInputStream)
        {
            segments.AddText(head);
            segments.AddCallbackStream(new AbortedReadStream(), null);
            return null;
        }

        if (segments.StandardInputFileSize is > 0 and long size)
        {
            segments.AddText(head);
            segments.AddStream(new FailingReadStream(), encoder is null ? size : encoder.EncodedLength(size));
            return null;
        }

        using MemoryStream copy = new();
        try
        {
            await input.CopyToAsync(copy, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            return TransferResult.Failure(CurlExitCode.ReadError, ReadFailedMessage);
        }

        segments.AddText(head);
        segments.MarkStandardInputData();
        segments.StandardInputFileSize = StandardInputIsFile() ? copy.Length : 0;
        AddData(segments, copy.ToArray(), encoder, forMail);
        return null;
    }

    /// <summary>
    /// Adds a <see cref="MultipartFormPartKind.Text" />, <see cref="MultipartFormPartKind.Bytes" /> or
    /// <see cref="MultipartFormPartKind.Reader" /> part: its headers, then its text, its bytes as they
    /// are, or the stream its <see cref="MultipartFormPart.OpenContent" /> opens.
    /// </summary>
    private void AddPartWithoutFile(MultipartBodySegments segments, MultipartFormPart part, string? disposition, MultipartNameEscaping nameEscaping, bool forMail, MultipartPartEncoder? encoder)
    {
        segments.AddText(MultipartPartHeaders.Format(part, disposition, null, encoder?.Name, nameEscaping, forMail, out _));
        switch (part.Kind)
        {
            case MultipartFormPartKind.Bytes:
                AddData(segments, part.Bytes.ToArray(), encoder, forMail);
                break;
            case MultipartFormPartKind.Reader:
                AddReaderData(segments, part.OpenContent?.Invoke() ?? Stream.Null, part.ContentLength, encoder);
                break;
            default:
                AddTextData(segments, part, encoder, forMail);
                break;
        }
    }

    /// <summary>
    /// Adds a reader part's stream, encoded as it is sent when its encoder encodes; it is never read
    /// ahead, so a <c>7bit</c> refusal fails the read that reaches it, as libcurl meets a callback part's.
    /// </summary>
    private static void AddReaderData(MultipartBodySegments segments, Stream content, long? length, MultipartPartEncoder? encoder)
    {
        if (encoder is null || encoder.PassesDataThrough)
        {
            segments.AddCallbackStream(content, length);
            return;
        }

        segments.AddCallbackStream(encoder.EncodeWhileReading(content, length), encoder.EncodedLength(length));
    }

    private void AddTextData(MultipartBodySegments segments, MultipartFormPart part, MultipartPartEncoder? encoder, bool forMail)
    {
        if (encoder is null)
        {
            segments.AddText(part.Content);
            return;
        }

        AddEncodedData(segments, textEncoding.GetBytes(part.Content), encoder, forMail);
    }

    /// <summary>Adds <paramref name="data" />, whose length is known, encoded when there is an encoder.</summary>
    private void AddData(MultipartBodySegments segments, byte[] data, MultipartPartEncoder? encoder, bool forMail)
    {
        if (encoder is null)
        {
            segments.AddStream(new MemoryStream(data, writable: false), data.Length);
            return;
        }

        AddEncodedData(segments, data, encoder, forMail);
    }

    /// <summary>
    /// Adds <paramref name="data" /> encoded; in a mail message a <c>7bit</c> part is encoded as
    /// it is sent, so the bytes before a byte above 127 go out after <c>DATA</c> and the read
    /// that reaches it fails, as curl 8.21.0 sends it (measured, BL-2025), while a form's
    /// refused data fails the body before it connects.
    /// </summary>
    private void AddEncodedData(MultipartBodySegments segments, byte[] data, MultipartPartEncoder encoder, bool forMail)
    {
        if ((forMail || SevenBitRefusalWaitsForSend) && encoder.CanRefuseData)
        {
            segments.AddStream(encoder.EncodeWhileReading(new MemoryStream(data, writable: false), data.Length), data.Length);
            return;
        }

        byte[]? encoded = encoder.Encode(data);
        if (encoded is null)
        {
            segments.AddRefusedData();
            return;
        }

        long? length = encoder.EncodedLength(data.Length);
        segments.AddStream(new MemoryStream(encoded, writable: false), length);
    }

    /// <summary>
    /// The part data of a closed standard input: every read throws a
    /// <see cref="RequestBodyReadFailedException" /> with exit 42,
    /// <see cref="CurlExitCode.AbortedByCallback" />, and curl's message for it. It derives from
    /// <see cref="MemoryStream" /> so every other read overload comes to this one.
    /// </summary>
    /// <summary>
    /// The body a later transfer sends once standard input is drained: <paramref name="drained" /> up to
    /// <paramref name="standardInputDataOffset" />, where its <c>@-</c> data should start, then a read that fails,
    /// declared as long as the first body. curl 8.24.0 connects, sends the request head and that much, and ends with
    /// exit 26 <see cref="ReadFailedMessage" /> (BL-7204, ADR-1901).
    /// </summary>
    /// <param name="drained">The body built from the drained standard input, whose content the caller still disposes.</param>
    /// <param name="standardInputDataOffset">The build's <see cref="MultipartFormBuildResult.StandardInputDataOffset" />.</param>
    /// <param name="declaredLength">The first body's length.</param>
    /// <returns>The failing body.</returns>
    public static StreamBody FailingWhereStandardInputRanOut(StreamBody drained, long standardInputDataOffset, long declaredLength)
    {
        ArgumentNullException.ThrowIfNull(drained);
        return new StreamBody(new ReadFailsAfterPrefixStream(drained.Content, standardInputDataOffset), declaredLength, drained.ContentType);
    }

    private sealed class ReadFailsAfterPrefixStream(Stream content, long prefixLength) : MemoryStream
    {
        private long remaining = prefixLength;

        public override bool CanSeek => false;

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (remaining == 0)
            {
                throw new RequestBodyReadFailedException(ReadFailedMessage);
            }

            int read = content.Read(buffer, offset, (int)Math.Min(count, remaining));
            remaining -= read;
            return read;
        }
    }

    private sealed class UnreadableFileStream : MemoryStream
    {
        public override int Read(byte[] buffer, int offset, int count) =>
            throw new RequestBodyReadFailedException(string.Empty);
    }

    private sealed class FailingReadStream : MemoryStream
    {
        public override int Read(byte[] buffer, int offset, int count) =>
            throw new RequestBodyReadFailedException(ReadFailedMessage);
    }

    private sealed class AbortedReadStream : MemoryStream
    {
        public override int Read(byte[] buffer, int offset, int count) =>
            throw new RequestBodyReadFailedException(CurlExitCode.AbortedByCallback, AbortedByCallbackMessage);
    }
}
