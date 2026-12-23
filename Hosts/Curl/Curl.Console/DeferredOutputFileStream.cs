using System.Globalization;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// The write-only stream behind one output file - an <c>-o</c> name, or a remote name from
/// <c>-O</c> or <c>-J</c>, under any <c>--output-dir</c> - which opens the file on the first
/// write rather than up front, as curl 8.21.0 does.
/// </summary>
/// <param name="fileSystem">Opens the file.</param>
/// <param name="path">The file to open, as the runner resolved it: rewritten by <see cref="WindowsOutputFileNameSanitizer" /> on Windows and put under <c>--output-dir</c>.</param>
/// <param name="writeMode">
/// <see cref="FileWriteMode.Truncate" /> for a whole transfer;
/// <see cref="FileWriteMode.Append" /> when <c>-C</c> / <c>--continue-at</c> resumes it, as
/// curl opens the file <c>"ab"</c> then.
/// </param>
/// <param name="clobber">
/// The <c>--clobber</c> / <c>--no-clobber</c> choice: <see langword="false" /> opens a whole
/// transfer's file only when nothing is there and otherwise takes the first free
/// <c>&lt;path&gt;.1</c> ... <c>&lt;path&gt;.99</c>; <see langword="true" /> overwrites even a
/// <c>-J</c> name; <see langword="null" />, the default, overwrites an <c>-o</c> or <c>-O</c> file
/// and not a <c>-J</c> one.
/// </param>
/// <param name="lastNumberedName">The highest number <c>--no-clobber</c> tries (<see cref="NoClobberLimit" />); <see cref="NoClobberFileName.LastNumber" />, the default.</param>
/// <param name="numbersPastDirectories">
/// Whether <c>--no-clobber</c> takes a directory for a taken name, as Linux and macOS curl does, whose exclusive
/// create of a directory fails with <c>EEXIST</c>; <see langword="false" />, the default, as on Windows, where it
/// fails with <c>EACCES</c> and curl gives up (STD-535, BL-7008).
/// </param>
/// <param name="refusesEscapedByteNames">Whether a name holding an escaped byte is refused without a warning, as on Windows, where argument bytes are never escaped; <see langword="false" />, the default.</param>
/// <param name="openUnderRawBytes">
/// Opens a name holding an argument byte that is not valid UTF-8 under its raw bytes
/// (<see cref="IOutputPaths.OpenUnderRawBytes" />); <see langword="null" />, the default, opens every
/// name through <paramref name="fileSystem" />.
/// </param>
/// <remarks>
/// <para>
/// Opening late is what gives curl's messages: when the file cannot be created, the
/// first write fails with an <see cref="IOException" />, and
/// <see cref="CompleteAsync" /> replaces the handler's write-failure result with curl's
/// <c>client returned ERROR on write of N bytes</c>, N being the size of that first write.
/// </para>
/// <para>
/// A successful transfer that wrote nothing still creates an empty file, in
/// <see cref="CompleteAsync" />; when that open fails the result is exit 23 with no
/// message, which is what curl 8.21.0 prints under <c>-sS</c> (measured 2026-09-26).
/// A result with <see cref="TransferResult.TimeConditionUnmet" /> set is the exception: it
/// creates no file and leaves an existing one untouched, as curl 8.21.0 does for an unmet
/// <c>-z</c>/<c>--time-cond</c>. So is any HTTP <c>304</c>, with or without a condition
/// (<c>--etag-compare</c>, a hand-written <c>If-None-Match</c>): curl 8.22.0 leaves the file
/// absent or untouched, while a bodiless <c>204</c> still creates it empty (measured
/// 2026-10-19, upstream test 1566, BL-2868).
/// </para>
/// <para>
/// Either failed open also sets <see cref="OpenFailureWarning" />, the warning curl prints
/// before its exit 23 line unless <c>-s</c> was given.
/// </para>
/// <para>
/// Only <see cref="Stream.WriteAsync(ReadOnlyMemory{byte}, CancellationToken)" /> is
/// supported, which every handler writes with: the first write opens the file asynchronously
/// through the file system. Once it is open each write reaches the file synchronously, as
/// curl's <c>fwrite</c> does (BL-1675).
/// </para>
/// </remarks>
internal sealed class DeferredOutputFileStream(IFileSystem fileSystem, string path, FileWriteMode writeMode, bool? clobber = null, Func<byte[], FileWriteMode, UnixFileMode, FileOpenResult>? openUnderRawBytes = null, int lastNumberedName = NoClobberFileName.LastNumber, bool refusesEscapedByteNames = false, bool numbersPastDirectories = false) : Stream
{
    /// <summary>
    /// The mode a newly created <c>-o</c> file receives on a POSIX system, before the umask:
    /// <c>0666</c>, what curl's <c>fopen</c> of the file uses. <c>--create-file-mode</c> does
    /// not apply to <c>-o</c>.
    /// </summary>
    internal const UnixFileMode CreateMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite
        | UnixFileMode.GroupRead | UnixFileMode.GroupWrite
        | UnixFileMode.OtherRead | UnixFileMode.OtherWrite;

    /// <summary>
    /// HTTP <c>304 Not Modified</c>, after which no empty file is created.
    /// </summary>
    private const int NotModified = 304;

    /// <summary>
    /// The highest number <c>--no-clobber</c> puts in a taken name: curl 8.23.0 tries
    /// 1 to 9999 (curl 8.21.0 stopped at 99).
    /// </summary>
    internal const int LastNumberedName = NoClobberFileName.LastNumber;

    /// <summary>The open file, or <see langword="null" /> before the first open and after a failed one.</summary>
    private Stream? file;

    /// <summary>
    /// The <c>%{errormsg}</c> of a successful transfer whose file could not be flushed when it
    /// was closed: curl 8.18.0's <c>Failed writing received data to disk/application</c>,
    /// measured with <c>-o /dev/full</c>. It is its own string instance, compared by reference,
    /// so the error line printed for it is curl's <c>curl: curl: (23) Failed writing body</c>.
    /// </summary>
    internal static readonly string CloseFailureMessage = new(CurlCommandRunner.WriteReceivedDataFailedMessage.AsSpan());

    /// <summary>
    /// How the next open treats existing content: the constructor's write mode, until
    /// <see cref="TakeRemoteName" /> switches it for a <c>-J</c> name.
    /// </summary>
    private FileWriteMode openMode = writeMode;

    /// <summary>
    /// The size of the write (or of the <c>Content-Disposition</c> line) that failed because the
    /// file could not be opened, which <c>client returned ERROR on write of N bytes</c> reports;
    /// <see langword="null" /> while none has failed.
    /// </summary>
    private long? failedWriteLength;

    /// <summary>
    /// The <c>-i</c> or <c>-I</c> head lines of a <c>-J</c> transfer that arrived before the file was opened, or
    /// <see langword="null" /> for none (<see cref="WriteHeadThroughAsync" />).
    /// </summary>
    private MemoryStream? heldHead;

    /// <summary>Whether what is being written is a head for <see cref="heldHead" />, not the body.</summary>
    private bool holdsHead;

    /// <summary>
    /// Gets a value indicating whether an attempt that succeeded without a body could not create its empty file.
    /// </summary>
    internal bool EmptyFileCreationFailed { get; private set; }

    /// <summary>
    /// Whether a flush after a write failed, so bytes a write accepted may never reach the file.
    /// </summary>
    private bool lostWrittenBytes;

    /// <summary>
    /// The file's length when it was opened, or the end of the bytes <see cref="KeepForRetry" />
    /// last kept: where <see cref="TruncateForRetry" /> cuts back to.
    /// </summary>
    private long lengthAtAttemptStart;

    /// <summary>
    /// The bytes past <see cref="lengthAtAttemptStart" /> that earlier attempts left in place
    /// (<see cref="LeaveForRetry" />), which <see cref="AttemptBytesWritten" /> does not count.
    /// </summary>
    private long bytesLeftByEarlierAttempts;

    /// <summary>
    /// Gets a value indicating whether this attempt wrote bytes its handler declared unrepeatable
    /// (<see cref="UnrepeatableOutput" />, ADR-1692), so <c>--retry</c> keeps them. <see cref="KeepForRetry" /> clears it.
    /// </summary>
    internal bool HoldsUnrepeatableBytes { get; private set; }

    /// <summary>
    /// Gets the file this stream writes: the path it was created with, until
    /// <see cref="TryOpenUnderNameAsync" /> renames it for <c>-J</c>.
    /// </summary>
    internal string Path { get; private set; } = path;

    /// <summary>Gets a value indicating whether the file has been opened.</summary>
    internal bool IsOpen => file is not null;

    /// <summary>
    /// Gets a value indicating whether <see cref="CompleteAsync" /> opened the file only to create it
    /// empty after a transfer that wrote nothing, as curl does after it has set <c>--xattr</c>'s
    /// attributes, so the file gets none.
    /// </summary>
    internal bool CreatedEmptyAfterTransfer { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the file is open because the transfer opened it, by a write or
    /// before it started, rather than because <see cref="CompleteAsync" /> created it empty.
    /// </summary>
    internal bool OpenedForTheTransfer => IsOpen && !CreatedEmptyAfterTransfer;

    /// <summary>
    /// Gets curl's <c>Warning: Failed to open the file &lt;path&gt;: &lt;reason&gt;</c> line once an
    /// open of the file has failed, or <see langword="null" /> while none has.
    /// </summary>
    internal string? OpenFailureWarning { get; private set; }

    /// <summary>
    /// Gets the size of the write (or of the <c>Content-Disposition</c> line) that failed because the
    /// file could not be opened, or <see langword="null" /> while none has.
    /// </summary>
    internal long? FailedWriteLength => failedWriteLength;

    /// <summary>
    /// Hands over <see cref="OpenFailureWarning" /> to be printed where the failure is reported, and clears it
    /// so the end of the transfer does not print it again.
    /// </summary>
    /// <returns>The warning, or <see langword="null" /> when none is pending.</returns>
    internal string? TakeOpenFailureWarning()
    {
        string? warning = OpenFailureWarning;
        OpenFailureWarning = null;

        return warning;
    }

    /// <summary>
    /// Gets a value indicating whether a <c>Content-Disposition</c> header has named the file
    /// (<see cref="TryOpenUnderNameAsync" />), whether or not it could then be opened. It lasts
    /// for the whole transfer, <c>--retry</c> attempts included, as curl 8.21.0's
    /// <c>honor_cd_filename</c> does: a later attempt takes no name from its headers and opens
    /// the named file on its first body write (upstream test 3036, BL-1849).
    /// </summary>
    internal bool NamedByContentDisposition { get; private set; }

    /// <inheritdoc />
    public override bool CanRead => false;

    /// <inheritdoc />
    public override bool CanSeek => false;

    /// <inheritdoc />
    public override bool CanWrite => true;

    /// <inheritdoc />
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>
    /// The size of the buffer C stdio gives a file: a write smaller than this to a file whose
    /// handle has already failed is held there, and only <c>fclose</c> reports the failure.
    /// </summary>
    internal const int StdioBufferSize = 4096;

    /// <inheritdoc />
    /// <remarks>A file a failed flush has already closed is left alone; <see cref="CompleteAsync" /> reports it.</remarks>
    public override void Flush()
    {
        if (file is { CanWrite: true } open)
        {
            open.Flush();
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// A file a failed flush has already closed is left alone; <see cref="CompleteAsync" /> reports it.
    /// A flush that asks for confirmed delivery (<see cref="OutputDeliveryConfirmation" />, ADR-1688) instead
    /// throws for such a file, and for one a flush after an earlier write failed on. A flush that declares the bytes
    /// unrepeatable (<see cref="UnrepeatableOutput" />, ADR-1692) is recorded in <see cref="HoldsUnrepeatableBytes" />.
    /// </remarks>
    /// <exception cref="IOException">The flush failed, or confirmed delivery was asked for and bytes were lost.</exception>
    public override Task FlushAsync(CancellationToken cancellationToken)
    {
        HoldsUnrepeatableBytes |= UnrepeatableOutput.IsDeclared;
        if (file is not { } open)
        {
            return Task.CompletedTask;
        }

        if (OutputDeliveryConfirmation.IsRequested && (lostWrittenBytes || !open.CanWrite))
        {
            return Task.FromException(new IOException($"Could not write the output file {Path}."));
        }

        return open.CanWrite ? open.FlushAsync(cancellationToken) : Task.CompletedTask;
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Always; write asynchronously instead.</exception>
    public override void Write(byte[] buffer, int offset, int count) =>
        throw new NotSupportedException("The -o file opens asynchronously; write with WriteAsync.");

    /// <inheritdoc />
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc />
    /// <exception cref="IOException">The file could not be created.</exception>
    /// <remarks>
    /// Once the file is open a write is made synchronously, through
    /// <see cref="WriteToOpenFile" />, so a transfer's per-chunk writes allocate nothing here
    /// (BL-1289) and wait on no thread-pool hop (BL-1675).
    /// </remarks>
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
        file is { } open ? WriteToOpenFile(open, buffer, cancellationToken) : WriteBeforeOpenAsync(buffer, cancellationToken);

    /// <summary>
    /// Writes <paramref name="buffer" /> to the open file synchronously, as curl's <c>fwrite</c>
    /// does, and returns a completed task, or a cancelled one without writing when
    /// <paramref name="cancellationToken" /> is already cancelled. A failed write comes back as
    /// a faulted task rather than a throw.
    /// </summary>
    /// <remarks>
    /// The file system opens a synchronous handle, so this write costs one system call. Its
    /// <see cref="Stream.WriteAsync(ReadOnlyMemory{byte}, CancellationToken)" /> would queue
    /// each write to the thread pool, which cost a 50 MiB download about a sixth of its wall
    /// time against curl's (measured, BL-1675, AF-0048).
    /// </remarks>
    /// <param name="open">The open file.</param>
    /// <param name="buffer">The bytes to write.</param>
    /// <param name="cancellationToken">Cancels the write before it starts.</param>
    /// <returns>A task that has already completed.</returns>
    private ValueTask WriteToOpenFile(Stream open, ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromCanceled(cancellationToken);
        }

        if (!open.CanWrite)
        {
            return WriteToClosedFile(buffer.Length);
        }

        try
        {
            open.Write(buffer.Span);
            FlushIgnoringFailure(open);
            return ValueTask.CompletedTask;
        }
        catch (IOException exception)
        {
            return ValueTask.FromException(exception);
        }
    }

    /// <summary>
    /// Answers a write to a file that a failed flush has already closed - a <c>-J</c> name of
    /// <c>conin$</c> on Windows, whose handle takes no bytes (STD-209) - as curl's <c>fwrite</c> does:
    /// a write smaller than <see cref="StdioBufferSize" /> stays in the stdio buffer and succeeds,
    /// leaving <see cref="CompleteAsync" /> to report curl's <c>Failed writing body</c>; a larger one
    /// fails.
    /// </summary>
    /// <param name="length">The size of the write.</param>
    /// <returns>A completed task, or one faulted with an <see cref="IOException" />.</returns>
    private static ValueTask WriteToClosedFile(int length) =>
        length < StdioBufferSize
            ? ValueTask.CompletedTask
            : ValueTask.FromException(new IOException("The output file was closed by a failed write."));

    /// <summary>
    /// Pushes what the file stream buffers out to the file, so a process killed mid-transfer leaves
    /// the bytes received so far, as curl 8.22.0 does on Windows (CGR-237). A failure is left for
    /// <see cref="CompleteAsync" />'s flush to report, as curl reports it at <c>fclose</c> (CGR-026).
    /// </summary>
    /// <param name="open">The open file.</param>
    private void FlushIgnoringFailure(Stream open)
    {
        try
        {
            open.Flush();
        }
        catch (IOException)
        {
            lostWrittenBytes = true;
        }
    }

    /// <summary>
    /// Writes the lines of a <c>-J</c> transfer's head to <paramref name="target" />, which may pass them on to this
    /// file. When they reach it before it is open they are held, and go into it once the body, or the end of a transfer
    /// without one, opens it: a later <c>Location</c> may still name the file, and curl 8.24.0 leaves none behind when
    /// the transfer fails before its body (measured, BL-7153).
    /// </summary>
    /// <param name="target">Where the header lines go.</param>
    /// <param name="head">The lines.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the lines are written or held.</returns>
    internal async ValueTask WriteHeadThroughAsync(Stream target, ReadOnlyMemory<byte> head, CancellationToken cancellationToken)
    {
        holdsHead = !NamedByContentDisposition;
        try
        {
            await target.WriteAsync(head, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            holdsHead = false;
        }
    }

    private ValueTask WriteBeforeOpenAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        if (!holdsHead)
        {
            return OpenAndWriteAsync(buffer, cancellationToken);
        }

        heldHead ??= new MemoryStream();
        heldHead.Write(buffer.Span);
        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// Opens the file for the first write and writes <paramref name="buffer" /> to it.
    /// </summary>
    /// <param name="buffer">The bytes to write.</param>
    /// <param name="cancellationToken">Cancels the open and the write.</param>
    /// <returns>A task that completes when the bytes are written.</returns>
    /// <exception cref="IOException">The file could not be created.</exception>
    private async ValueTask OpenAndWriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        Stream? target = await TryOpenWithHeldHeadAsync(cancellationToken).ConfigureAwait(false);

        if (target is null)
        {
            failedWriteLength ??= buffer.Length;
            throw new IOException($"Could not create the output file {Path}.");
        }

        await target.WriteAsync(buffer, cancellationToken).ConfigureAwait(false);
        FlushIgnoringFailure(target);
    }

    /// <summary>
    /// Settles the transfer's result once the handler has finished with the file.
    /// </summary>
    /// <param name="result">The handler's result.</param>
    /// <returns>
    /// curl's <c>client returned ERROR on write of N bytes</c> when the file could not be
    /// created, N being the size of the first write that failed; exit 23 with no message
    /// when a successful transfer wrote nothing, was not skipped by an unmet time
    /// condition, was not answered <c>304</c>, and the empty file could not be created;
    /// otherwise <paramref name="result" />.
    /// </returns>
    internal async ValueTask<TransferResult> CompleteAsync(TransferResult result)
    {
        if (failedWriteLength is { } length)
        {
            return WriteFailure(length) with { Report = WithoutRedirectUrl(result.Report) };
        }

        if (file is { } open)
        {
            return result.IsSuccess && !await TryFlushAsync(open).ConfigureAwait(false)
                ? TransferResult.Failure(CurlExitCode.WriteError, CloseFailureMessage) with { Report = result.Report }
                : result;
        }

        return await CreateEmptyFileAfterAsync(result).ConfigureAwait(false);
    }

    /// <summary>
    /// Ends one attempt of a transfer before <c>--retry</c> judges it: a successful one that wrote nothing creates the
    /// file now, holding only a held head, so that a file it cannot create ends the transfer with exit 23 and no retry,
    /// and a retried attempt's <c>Location</c> finds the file open, as with curl 8.24.0 (measured, BL-7153). The head of
    /// an attempt that failed before its body is dropped.
    /// </summary>
    /// <param name="result">The attempt's result.</param>
    /// <returns>The result, or exit 23 with no message when the empty file could not be created.</returns>
    internal async ValueTask<TransferResult> EndAttemptAsync(TransferResult result)
    {
        TransferResult ended = file is null && failedWriteLength is null
            ? await CreateEmptyFileAfterAsync(result).ConfigureAwait(false)
            : result;
        heldHead = null;

        return ended;
    }

    private async ValueTask<TransferResult> CreateEmptyFileAfterAsync(TransferResult result)
    {
        CreatedEmptyAfterTransfer = CreatesEmptyFileAfter(result);
        if (!CreatedEmptyAfterTransfer || await TryOpenWithHeldHeadAsync(CancellationToken.None).ConfigureAwait(false) is not null)
        {
            return result;
        }

        EmptyFileCreationFailed = true;
        return WithCloseFailure(result with { ExitCode = CurlExitCode.WriteError });
    }

    /// <summary>
    /// Drops the redirect target from a report: curl aborts a transfer whose body cannot be written before it
    /// reads <c>Location</c>, so <c>%{redirect_url}</c> is empty (curl 8.23.0, BL-6237).
    /// </summary>
    /// <param name="report">The handler's report, or <see langword="null" /> for none.</param>
    /// <returns>The report without its redirect URL, or <see langword="null" />.</returns>
    private static TransferReport? WithoutRedirectUrl(TransferReport? report) => report is null ? null : report with { RedirectUrl = null };

    /// <summary>
    /// Gives a response that arrived whole but whose empty file could not be created curl's <c>%{errormsg}</c>,
    /// keeping its report: curl 8.23.0 still prints the status, connection count and port (BL-6237).
    /// </summary>
    /// <param name="result">The exit 23 result built from the successful one.</param>
    /// <returns>The result whose <c>%{errormsg}</c> is <see cref="CloseFailureMessage" />, the stderr line unchanged.</returns>
    private static TransferResult WithCloseFailure(TransferResult result) => result with { WriteOutErrorMessage = CloseFailureMessage };
    /// <summary>
    /// Flushes what the open file still buffers, as curl's <c>fclose</c> of the file does.
    /// </summary>
    /// <param name="open">The open file.</param>
    /// <returns>
    /// <see langword="false" /> when the flush failed (a full disk, <c>/dev/full</c>), or an earlier
    /// failed flush has already closed the file.
    /// </returns>
    private static async ValueTask<bool> TryFlushAsync(Stream open)
    {
        if (!open.CanWrite)
        {
            return false;
        }

        try
        {
            await open.FlushAsync().ConfigureAwait(false);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }

    /// <summary>
    /// Whether a transfer that wrote nothing creates the file empty: only a success that no
    /// unmet time condition skipped and that was not answered <c>304</c>.
    /// </summary>
    private static bool CreatesEmptyFileAfter(TransferResult result) =>
        result.IsSuccess && !result.TimeConditionUnmet && result.Report?.ResponseCode != NotModified;

    /// <summary>
    /// Settles an attempt <c>--retry</c> is about to run again, as curl 8.21.0 reports each attempt
    /// on its own: when the file could not be opened during it, the attempt's result becomes curl's
    /// <c>client returned ERROR on write of N bytes</c> and <see cref="OpenFailureWarning" /> is handed
    /// over to be printed with it; both are then cleared, so the next attempt's open is reported
    /// for that attempt alone (upstream test 3036, BL-1849).
    /// </summary>
    /// <param name="attempt">The handler's result for the retried attempt.</param>
    /// <returns>
    /// The attempt's result, or the write failure when the file could not be opened, and the
    /// open-failure warning to print, or <see langword="null" /> for none.
    /// </returns>
    internal (TransferResult Result, string? Warning) SettleRetriedAttempt(TransferResult attempt)
    {
        string? warning = OpenFailureWarning;
        TransferResult result = failedWriteLength is { } length ? WriteFailure(length) with { Report = attempt.Report } : attempt;
        OpenFailureWarning = null;
        failedWriteLength = null;
        CreatedEmptyAfterTransfer = false;

        return (result, warning);
    }

    /// <summary>
    /// Gives curl's exit 23 result for a write of <paramref name="length" /> bytes the file could
    /// not take because it could not be opened.
    /// </summary>
    /// <param name="length">The size of the write that failed.</param>
    /// <returns><c>client returned ERROR on write of N bytes</c>, exit 23.</returns>
    private static TransferResult WriteFailure(long length) =>
        TransferResult.Failure(
            CurlExitCode.WriteError,
            "client returned ERROR on write of " + length.ToString(CultureInfo.InvariantCulture) + " bytes");

    /// <summary>
    /// Opens the file now rather than on the first write, as curl 8.21.0 does for a resumed
    /// transfer. A failed open here does not set <see cref="OpenFailureWarning" />: curl
    /// reports it with its own <c>curl: cannot open</c> line instead.
    /// </summary>
    /// <returns><see langword="true" /> when the file is open.</returns>
    internal async ValueTask<bool> TryOpenNowAsync()
    {
        FileOpenResult opened = await OpenAsync(openMode, CancellationToken.None).ConfigureAwait(false);
        Adopt(opened.Content);

        return opened.IsOpen;
    }

    /// <summary>
    /// Renames the file to the <c>-J</c> name a <c>Content-Disposition</c> header gave and opens
    /// it now, as curl 8.21.0 does when it reads that header; a failure makes the transfer's
    /// result curl's <c>client returned ERROR on write of N bytes</c>, N being the header line's
    /// length, and sets <see cref="OpenFailureWarning" />.
    /// </summary>
    /// <param name="newPath">The file to open.</param>
    /// <param name="headerLineLength">The length of the <c>Content-Disposition</c> line, CR LF included.</param>
    /// <param name="cancellationToken">Cancels the open.</param>
    /// <returns><see langword="true" /> when the file is open.</returns>
    /// <remarks>
    /// <para>
    /// The file is opened <see cref="FileWriteMode.CreateNew" />, as curl opens it with
    /// <c>O_EXCL</c>: a file already under that name - even one another process created a
    /// moment ago - is kept, and the open fails with curl's
    /// <c>Warning: Failed to open the file x.txt: File exists</c>. <c>--no-clobber</c> takes the
    /// first free numbered name instead, and <c>--clobber</c> overwrites it, as curl 8.21.0 does
    /// (measured 2026-09-28, BL-492 Notes).
    /// </para>
    /// <para>
    /// An empty name fails as curl's <c>fopen("")</c> does, with <c>No such file or directory</c>,
    /// without asking the file system.
    /// </para>
    /// <para>
    /// On Windows a name holding a byte that is not valid UTF-8 cannot become a wide-character name, so
    /// it fails the same way, with no warning and no file, as curl 8.23.0's does (STD-381, ADR-1574).
    /// Linux and macOS open the raw bytes.
    /// </para>
    /// </remarks>
    internal async ValueTask<bool> TryOpenUnderNameAsync(string newPath, int headerLineLength, CancellationToken cancellationToken)
    {
        TakeRemoteName(newPath);
        NamedByContentDisposition = true;
        if (newPath.Length == 0)
        {
            FailOpen(OutputFileOpenWarning.For(newPath, FileAccessStatus.NotFound), headerLineLength);

            return false;
        }

        if (refusesEscapedByteNames && RawByteFileName.HoldsEscapedByte(newPath))
        {
            FailOpen(null, headerLineLength);

            return false;
        }

        if (await TryOpenAsync(cancellationToken).ConfigureAwait(false) is null)
        {
            failedWriteLength = headerLineLength;

            return false;
        }

        return true;
    }

    /// <summary>
    /// Names the file, which is not open yet, as the server's <c>Content-Disposition</c> or <c>Location</c> asks under
    /// <c>-J</c>. A file already there is kept and the open fails, unless <c>--clobber</c> was given (curl 8.24.0,
    /// STD-605).
    /// </summary>
    /// <param name="newPath">The file to open.</param>
    internal void TakeRemoteName(string newPath)
    {
        Path = newPath;
        openMode = clobber == true ? FileWriteMode.Truncate : FileWriteMode.CreateNew;
    }

    /// <summary>
    /// Records that the file could not be opened for a reason found before the open, such as a
    /// <c>-J</c> name arriving for a file a <c>-C</c> resume already opened.
    /// </summary>
    /// <param name="warning">The warning line curl prints for it, or <see langword="null" /> for none.</param>
    /// <param name="writeLength">The length curl's <c>client returned ERROR on write of N bytes</c> reports.</param>
    internal void FailOpen(string? warning, int writeLength)
    {
        OpenFailureWarning = warning;
        failedWriteLength = writeLength;
    }

    /// <inheritdoc />
    /// <remarks>
    /// A write the file's close cannot finish is ignored, as curl ignores its <c>fclose</c>
    /// failing after a failed transfer; after a successful one <see cref="CompleteAsync" /> has
    /// already flushed the file and reported the failure.
    /// </remarks>
    public override async ValueTask DisposeAsync()
    {
        try
        {
            if (file is not null)
            {
                await file.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch (IOException)
        {
        }

        await base.DisposeAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <remarks>A write the file's close cannot finish is ignored, as in <see cref="DisposeAsync" />.</remarks>
    protected override void Dispose(bool disposing)
    {
        try
        {
            file?.Dispose();
        }
        catch (IOException)
        {
        }

        base.Dispose(disposing);
    }

    /// <summary>
    /// Gets the bytes the current attempt wrote to the file: those past the length it had when it
    /// was opened, or when <see cref="KeepForRetry" /> last kept an attempt's bytes. A file not yet
    /// opened, or one that cannot seek, counts none, as curl 8.21.0 counts only a regular file.
    /// </summary>
    internal long AttemptBytesWritten => BytesPastAttemptStart - bytesLeftByEarlierAttempts;

    /// <summary>
    /// Gets the bytes past the length the file had when it was opened, or when
    /// <see cref="KeepForRetry" /> last kept an attempt's bytes: the ones <see cref="TruncateForRetry" /> cuts.
    /// </summary>
    private long BytesPastAttemptStart => file is { CanSeek: true } opened ? opened.Position - lengthAtAttemptStart : 0;

    /// <summary>
    /// Keeps the bytes the current attempt wrote, before <c>--retry</c> resumes the transfer after
    /// them, so the next attempt's bytes are the ones a later <see cref="TruncateForRetry" /> cuts.
    /// </summary>
    internal void KeepForRetry()
    {
        lengthAtAttemptStart += BytesPastAttemptStart;
        bytesLeftByEarlierAttempts = 0;
        HoldsUnrepeatableBytes = false;
    }

    /// <summary>
    /// Leaves the bytes the current attempt wrote where they are, before <c>--retry</c> runs the
    /// transfer again, without keeping them for a resume: the next attempt's
    /// <see cref="AttemptBytesWritten" /> counts only its own, and a later
    /// <see cref="TruncateForRetry" /> still cuts these too, as curl 8.21.0's <c>ftruncate</c> to the
    /// length at open does for an attempt that wrote only <c>-i</c> header lines (BL-2008).
    /// </summary>
    internal void LeaveForRetry() => bytesLeftByEarlierAttempts = BytesPastAttemptStart;

    /// <summary>
    /// Cuts the file back to the length it had when it was opened, or when
    /// <see cref="KeepForRetry" /> last kept an attempt's bytes, before <c>--retry</c> runs
    /// the transfer again, as curl 8.21.0 does (<c>ftruncate</c> to the length at open): a
    /// retried 503 written with <c>-o</c> left one copy of the body, not two (measured
    /// 2026-09-27, BL-241 Notes). A file not yet opened, or one that cannot seek, is left as
    /// it is.
    /// </summary>
    internal void TruncateForRetry()
    {
        if (file is { CanSeek: true } opened)
        {
            opened.Flush();
            if (!TrySetLength(opened, lengthAtAttemptStart))
            {
                LeaveForRetry();
                return;
            }

            opened.Position = lengthAtAttemptStart;
        }

        bytesLeftByEarlierAttempts = 0;
    }

    /// <summary>
    /// Cuts <paramref name="opened" /> to <paramref name="length" />, as curl's <c>ftruncate</c>
    /// does for a regular file only. A character device such as <c>/dev/null</c> reports that it
    /// can seek yet refuses the cut with an <see cref="IOException" /> (<c>EINVAL</c>); curl never
    /// truncates it, so the refusal is not an error and the device is left as it is (BL-6211).
    /// </summary>
    /// <param name="opened">The file to cut.</param>
    /// <param name="length">The length to cut it to.</param>
    /// <returns><see langword="true" /> when the file was cut; <see langword="false" /> when it is not a regular file.</returns>
    private static bool TrySetLength(Stream opened, long length)
    {
        try
        {
            opened.SetLength(length);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }

    /// <summary>
    /// Takes <paramref name="opened" /> as the file, and remembers its length for
    /// <see cref="TruncateForRetry" /> and <see cref="AttemptBytesWritten" />.
    /// </summary>
    /// <param name="opened">The file just opened, or <see langword="null" /> when the open failed.</param>
    private void Adopt(Stream? opened)
    {
        file = opened;
        lengthAtAttemptStart = opened is { CanSeek: true } ? opened.Length : 0;
    }

    /// <summary>
    /// Opens the file in its write mode - <see cref="FileWriteMode.CreateNew" /> once it has a
    /// <c>-J</c> name, or under <c>--no-clobber</c> - with <see cref="CreateMode" />. Under
    /// <c>--no-clobber</c> a name already taken moves on to <see cref="OpenFirstFreeNumberedNameAsync" />.
    /// </summary>
    /// <param name="cancellationToken">Cancels the open.</param>
    /// <returns>The open file, or <see langword="null" /> when it could not be opened.</returns>
    /// <remarks>
    /// The warning names the file asked for, not a numbered one, as curl 8.21.0's does (measured
    /// 2026-09-28, BL-492 Notes).
    /// </remarks>
    private async ValueTask<Stream?> TryOpenAsync(CancellationToken cancellationToken)
    {
        string requestedPath = Path;
        FileWriteMode mode = clobber == false && openMode == FileWriteMode.Truncate ? FileWriteMode.CreateNew : openMode;
        FileOpenResult opened = await OpenAsync(mode, cancellationToken).ConfigureAwait(false);
        if (clobber == false && IsTakenName(opened.Status))
        {
            opened = await OpenFirstFreeNumberedNameAsync(cancellationToken).ConfigureAwait(false);
        }

        Adopt(opened.Content);

        if (!opened.IsOpen)
        {
            OpenFailureWarning = OutputFileOpenWarning.For(requestedPath, opened.Status);
        }

        return file;
    }

    private async ValueTask<Stream?> TryOpenWithHeldHeadAsync(CancellationToken cancellationToken)
    {
        Stream? opened = await TryOpenAsync(cancellationToken).ConfigureAwait(false);
        if (opened is not null && heldHead is { } head)
        {
            heldHead = null;
            await opened.WriteAsync(head.ToArray(), cancellationToken).ConfigureAwait(false);
            FlushIgnoringFailure(opened);
        }

        return opened;
    }

    /// <summary>Tells whether an exclusive create failed because the name is taken, so <c>--no-clobber</c> numbers on.</summary>
    /// <param name="status">The open's status.</param>
    /// <returns><see langword="true" /> for an existing file, and for a directory under <c>numbersPastDirectories</c>.</returns>
    private bool IsTakenName(FileAccessStatus status) =>
        status == FileAccessStatus.AlreadyExists || (numbersPastDirectories && status == FileAccessStatus.IsDirectory);

    /// <summary>
    /// Opens <see cref="Path" /> with <paramref name="mode" /> and <see cref="CreateMode" />, under
    /// its raw bytes when it holds an argument byte that is not valid UTF-8 (<see cref="RawByteFileName" />).
    /// </summary>
    /// <param name="mode">How existing content is treated.</param>
    /// <param name="cancellationToken">Cancels the open.</param>
    /// <returns>The open's answer.</returns>
    private ValueTask<FileOpenResult> OpenAsync(FileWriteMode mode, CancellationToken cancellationToken) =>
        RawByteFileName.OpenForWriteAsync(fileSystem, Path, mode, CreateMode, openUnderRawBytes, cancellationToken);

    /// <summary>
    /// Creates <c>&lt;path&gt;.1</c>, then <c>.2</c>, and so on while each is already taken, up to
    /// <c>.99</c>, as curl 8.21.0's <c>--no-clobber</c> does: it stops before <c>.100</c>, whatever
    /// its manual says (measured 2026-09-28, BL-492 Notes). <see cref="Path" /> is taken on only
    /// when a numbered name opens; when none was free it stays the name asked for, which is what
    /// <c>%{filename_effective}</c> prints, as curl 8.24.0 does (BL-6775).
    /// </summary>
    /// <param name="cancellationToken">Cancels the opens.</param>
    /// <returns>The last open's answer.</returns>
    private async ValueTask<FileOpenResult> OpenFirstFreeNumberedNameAsync(CancellationToken cancellationToken)
    {
        string takenPath = Path;
        FileOpenResult opened;
        int number = 0;
        do
        {
            number++;
            Path = NoClobberFileName.Numbered(takenPath, number);
            opened = await OpenAsync(FileWriteMode.CreateNew, cancellationToken).ConfigureAwait(false);
        }
        while (IsTakenName(opened.Status) && number < lastNumberedName);

        if (!opened.IsOpen)
        {
            Path = takenPath;
        }

        return opened;
    }
}
