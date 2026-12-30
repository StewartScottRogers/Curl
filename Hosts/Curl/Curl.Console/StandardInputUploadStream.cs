using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Curl.Protocol.Abstractions;
using Microsoft.Win32.SafeHandles;

namespace Curl.Console;

/// <summary>
/// A read-only stream over standard input for <c>-T -</c> and <c>-T .</c> that cannot seek, so a
/// protocol handler never learns its size, whatever standard input is: curl 8.21.0 never sizes
/// standard input, so over HTTP/1.1 it sends the upload chunked with <c>Expect: 100-continue</c>
/// and under <c>-0</c> refuses it with exit 25, even when a file is redirected into it
/// (GF-0007, BL-1800). The bytes pass through unchanged. The wrapped stream is not owned.
/// It still tells the HTTP handler whether curl's seek callback could rewind it
/// (<see cref="CanRewind" />).
/// </summary>
/// <param name="inner">Standard input.</param>
internal class StandardInputUploadStream(Stream inner) : Stream, IRewindableUpload, IContentAtHandSource
{
    /// <summary>
    /// Gets a value indicating whether a read waits on nothing but the disk. No here: a pipe or a terminal may be silent for
    /// any length of time, and the request head must not wait for it. <see cref="RewindableStandardInputUploadStream" />, over a
    /// file, says otherwise.
    /// </summary>
    public virtual bool IsContentAtHand => false;

    /// <summary>
    /// Gets a value indicating whether <see cref="Read(byte[], int, int)" /> or
    /// <see cref="ReadAsync(Memory{byte}, CancellationToken)" /> has been called.
    /// </summary>
    public bool HasBeenRead { get; private set; }

    /// <summary>
    /// Gets a value indicating whether curl is blocked while it reads standard input (<see cref="BlocksCurl" />), a pipe or a
    /// terminal, rather than going on reading the connection meanwhile (measured, curl 8.24.0, ADR-2021).
    /// </summary>
    public bool BlocksWhileRead { get; private init; }

    // The last read when it had to wait for input and curl would give it up under -m; null for any other.
    private Task<int>? _readMaxTimeAborts;

    /// <summary>Gets a value indicating whether <c>-m</c> passing makes curl give up a read that waits for input (<see cref="MaxTimeAbortsReads" />).</summary>
    private bool GivesUpReadAtMaxTime { get; init; }

    /// <summary>
    /// Gets a value indicating whether a read that curl gives up when <c>-m</c> passes waits for input, or was cancelled while it did.
    /// </summary>
    public bool WaitsInReadThatMaxTimeAborts => _readMaxTimeAborts is { IsCompleted: false } or { IsCanceled: true };

    /// <summary>Gets or sets the stream the reads go to: standard input, or its seekable form once rewound.</summary>
    protected Stream Source { get; set; } = inner;

    /// <summary>
    /// Gives the stream for standard input: a <see cref="RewindableStandardInputUploadStream" /> when
    /// standard input is a seekable file (<paramref name="standardInput" /> itself, or what
    /// <paramref name="openSeekableStandardInput" /> gives), so an authentication retry resends the
    /// whole file as curl, whose <c>lseek</c> of stdin succeeds, does (STD-392, BL-6613); otherwise a
    /// plain one, which is never rewound.
    /// </summary>
    /// <param name="standardInput">Standard input.</param>
    /// <param name="openSeekableStandardInput">Opens standard input as a seekable stream, or gives <see langword="null" /> when it is not a file.</param>
    /// <param name="readsThroughSocket">Whether curl reads standard input through a socket (<see cref="ReadsThroughSocket" />), so the upload is a plain one that cannot be rewound once read.</param>
    /// <param name="blocksWhileRead">Whether curl is blocked while it reads standard input (<see cref="BlocksWhileRead" />).</param>
    /// <param name="givesUpReadAtMaxTime">Whether curl gives up a waiting read when <c>-m</c> passes (<see cref="MaxTimeAbortsReads" />).</param>
    /// <returns>The upload stream.</returns>
    internal static StandardInputUploadStream Over(Stream standardInput, Func<Stream?> openSeekableStandardInput, bool readsThroughSocket = false, bool blocksWhileRead = false, bool givesUpReadAtMaxTime = false)
    {
        if (readsThroughSocket)
        {
            return new StandardInputUploadStream(standardInput) { NeverSeeks = true };
        }

        Stream? seekable = standardInput.CanSeek ? standardInput : openSeekableStandardInput();
        return seekable is null ? new StandardInputUploadStream(standardInput) { BlocksWhileRead = blocksWhileRead, GivesUpReadAtMaxTime = givesUpReadAtMaxTime } : new RewindableStandardInputUploadStream(standardInput, seekable);
    }

    /// <summary>
    /// Tells whether curl reads standard input through a socket, as it does for <c>-T .</c> on Windows, where a pipe or a
    /// file cannot be read without blocking; its seek callback then always fails (measured, curl 8.24.0, ADR-1805).
    /// </summary>
    /// <param name="uploadFile">The <c>-T</c> file: <c>-</c> or <c>.</c>.</param>
    /// <param name="runsOnWindows">Whether Curl runs on Windows.</param>
    /// <returns><see langword="true" /> for <c>.</c> on Windows.</returns>
    internal static bool ReadsThroughSocket(string uploadFile, bool runsOnWindows) => runsOnWindows && uploadFile == ".";

    /// <summary>
    /// Tells whether curl is blocked while it reads standard input from a pipe or a terminal: for <c>-T -</c>, and off Windows
    /// also for <c>-T .</c> under <c>-m</c>, where curl waits for the input until the time is up (measured, curl 8.24.0, BL-7448).
    /// </summary>
    /// <param name="uploadFile">The <c>-T</c> file: <c>-</c> or <c>.</c>.</param>
    /// <param name="runsOnWindows">Whether Curl runs on Windows.</param>
    /// <param name="maxTime">The <c>-m</c> limit; <see langword="null" /> or zero for none.</param>
    /// <returns><see langword="true" /> when curl does nothing else while it waits for input.</returns>
    internal static bool BlocksCurl(string uploadFile, bool runsOnWindows, TimeSpan? maxTime) =>
        uploadFile == "-" || MaxTimeAbortsReads(runsOnWindows, maxTime);

    /// <summary>
    /// Tells whether curl's read of standard input waits for it no longer than <c>-m</c> and then aborts the transfer: off
    /// Windows, whenever <c>-m</c> is given (measured, curl 8.24.0, BL-7549).
    /// </summary>
    /// <param name="runsOnWindows">Whether Curl runs on Windows.</param>
    /// <param name="maxTime">The <c>-m</c> limit; <see langword="null" /> or zero for none.</param>
    /// <returns><see langword="true" /> when the read itself ends at the limit.</returns>
    internal static bool MaxTimeAbortsReads(bool runsOnWindows, TimeSpan? maxTime) =>
        !runsOnWindows && maxTime.GetValueOrDefault() > TimeSpan.Zero;

    /// <summary>
    /// Opens this process's standard input as a stream that seeks, which it does when a file is
    /// redirected into it and does not on a pipe, a terminal or a closed descriptor.
    /// </summary>
    /// <returns>The seekable stream, or <see langword="null" /> when standard input does not seek.</returns>
    [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-1579: the process's standard input picks the branch.")]
    internal static Stream? OpenSeekableProcessStandardInput()
    {
        try
        {
            FileStream descriptor = new(new SafeFileHandle(StandardInputDescriptor(), ownsHandle: false), FileAccess.Read, 1);
            if (descriptor.CanSeek)
            {
                return descriptor;
            }

            descriptor.Dispose();
            return null;
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Tells whether this process's standard input is a file redirected into it (<see cref="OpenSeekableProcessStandardInput" />).</summary>
    /// <returns><see langword="true" /> when standard input seeks.</returns>
    [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-1579: the process's standard input picks the branch.")]
    internal static bool ProcessStandardInputSeeks()
    {
        using Stream? seekable = OpenSeekableProcessStandardInput();
        return seekable is not null;
    }

    /// <summary>
    /// Gets a value indicating whether the C runtime's <c>lseek</c> of descriptor 0, the one curl's
    /// seek callback makes, succeeds: on Windows it does even on a pipe (measured, BL-2337 Notes);
    /// elsewhere it does when a file is redirected into standard input and fails on a pipe
    /// (ADR-1373). By default it is probed once for this process.
    /// </summary>
    internal bool SeekOfStandardInputSucceeds { get; init; } = SeekOfThisProcessStandardInputSucceeds();

    /// <summary>Gets a value indicating whether curl's seek callback fails whatever standard input is (<see cref="ReadsThroughSocket" />).</summary>
    private bool NeverSeeks { get; init; }

    /// <summary>
    /// Gets a value indicating whether curl could rewind standard input for a resend: when nothing
    /// has been read from it yet, since curl rewinds only a reader it has read from; or, unless curl reads
    /// it through a socket (<see cref="ReadsThroughSocket" />), when the
    /// wrapped stream can seek or <see cref="SeekOfStandardInputSucceeds" />. Off Windows,
    /// stdin read through a pipe cannot be rewound once read, so curl fails a chunked resend of it
    /// to an HTTP/1.0 server with exit 65 rather than 25 (ADR-0524, ADR-1373, BL-2337, BL-5910).
    /// </summary>
    public bool CanRewind => !HasBeenRead || (!NeverSeeks && (Source.CanSeek || SeekOfStandardInputSucceeds));

    /// <inheritdoc />
    public override bool CanRead => true;

    /// <inheritdoc />
    public override bool CanSeek => false;

    /// <inheritdoc />
    public override bool CanWrite => false;

    /// <inheritdoc />
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc />
    public override void Flush()
    {
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count)
    {
        HasBeenRead = true;
        return Source.Read(buffer, offset, count);
    }

    /// <inheritdoc />
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        HasBeenRead = true;
        ValueTask<int> read = Source.ReadAsync(buffer, cancellationToken);
        if (read.IsCompleted || !GivesUpReadAtMaxTime)
        {
            _readMaxTimeAborts = null;
            return read;
        }

        _readMaxTimeAborts = read.AsTask();
        return new ValueTask<int>(_readMaxTimeAborts);
    }

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <summary>
    /// Gives the operating system's handle of standard input: <c>GetStdHandle(STD_INPUT_HANDLE)</c> on Windows, descriptor 0 elsewhere.
    /// </summary>
    [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-1579: the platform picks the branch.")]
    private static nint StandardInputDescriptor() => OperatingSystem.IsWindows() ? GetStdHandle(-10) : 0;

    [DllImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern nint GetStdHandle(int standardHandleId);

    /// <summary>
    /// Tells whether <c>lseek</c> of this process's descriptor 0 succeeds: always on Windows, whose
    /// C runtime seeks a pipe too; elsewhere when .NET can seek the descriptor, which it learns
    /// from the same <c>lseek</c>, and not when standard input is closed (ADR-1373).
    /// </summary>
    [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-1373: the platform and the process's standard input pick the branch.")]
    private static bool SeekOfThisProcessStandardInputSucceeds()
    {
        if (OperatingSystem.IsWindows())
        {
            return true;
        }

        try
        {
            using FileStream descriptor = new(new SafeFileHandle(IntPtr.Zero, ownsHandle: false), FileAccess.Read, 1);
            return descriptor.CanSeek;
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
