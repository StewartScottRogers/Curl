using Curl.Cli;
using Curl.Core.FileSystem;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// --remote-time and --xattr on a finished output file.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// The earliest time curl 8.21.0 sets on a Windows file for <c>-R</c>, 1752-09-14T00:00:00Z
    /// in Unix seconds; an earlier source time is capped to it.
    /// </summary>
    private const long WindowsMinimumFileTimeUnixSeconds = -6857222400;

    /// <summary>
    /// The latest time curl 8.21.0 sets on a Windows file for <c>-R</c>, 30827-12-31T23:59:59Z
    /// in Unix seconds (<c>tool_filetime.c</c>); a later source time is capped to it.
    /// </summary>
    private const long WindowsMaximumFileTimeUnixSeconds = 910670515199;

    /// <summary>The warning curl 8.21.0 writes on Windows when it caps an <c>-R</c> time to the minimum.</summary>
    private const string FileTimeCappedToMinimumWarning = "Warning: Capping set filetime to minimum to avoid overflow";

    /// <summary>The warning curl 8.21.0 writes on Windows when it caps an <c>-R</c> time to the maximum.</summary>
    private const string FileTimeCappedToMaximumWarning = "Warning: Capping set filetime to max to avoid overflow";

    /// <summary>
    /// Stores <c>--xattr</c>'s attributes when it was given, the transfer succeeded, it opened the
    /// file itself rather than creating it empty afterwards, and the platform has a writer
    /// (<see cref="WriteExtendedAttributesAsync" />); otherwise does nothing.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="output">The output file's stream, closed.</param>
    /// <param name="url">The transfer's URL.</param>
    /// <param name="completed">The transfer's result.</param>
    /// <returns>A task that completes when the attributes are set or the warning written.</returns>
    private Task WriteRequestedExtendedAttributesAsync(
        CommandLineOptions options,
        DeferredOutputFileStream output,
        CurlUrl url,
        TransferResult completed) =>
        options.ExtendedAttributes && completed.IsSuccess && output.OpenedForTheTransfer && !DiscardsToWindowsNullDevice(output.Path)
            && extendedAttributeWriter is { } writer
            ? WriteExtendedAttributesAsync(options, writer, output.Path, url, completed)
            : Task.CompletedTask;

    /// <summary>
    /// Sets <paramref name="outputFile" />'s last-write time to the source's for <c>-R</c>, and
    /// when that fails prints <see cref="RemoteTimeFailureWarning" />'s line unless <c>-s</c>
    /// was given; the transfer's exit code is unchanged either way.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="outputFile">The closed <c>-o</c> file.</param>
    /// <param name="sourceLastWriteUnixSeconds">The source's last-write time in Unix seconds.</param>
    /// <returns>A task that completes when the time is set or the warning written.</returns>
    /// <remarks>
    /// curl 8.21.0 (Windows, measured 2026-09-26) mutes the warning under <c>-s</c> and under
    /// <c>-s -S</c> alike: <c>-S</c> brings back error messages, not warnings. The line is the
    /// Windows <c>CreateFile</c> form on Windows and the POSIX <c>strerror</c> form naming the
    /// file elsewhere, as <see cref="RemoteTimeFailureWarning" /> describes (BL-1433). On Windows a time outside <see cref="WindowsMinimumFileTimeUnixSeconds" /> to
    /// <see cref="WindowsMaximumFileTimeUnixSeconds" /> is first capped to the nearer end with
    /// <see cref="FileTimeCappedToMinimumWarning" /> or <see cref="FileTimeCappedToMaximumWarning" />
    /// (muted by <c>-s</c>), as curl 8.21.0's <c>setfiletime</c> caps it; off Windows it is
    /// set as given, as curl's <c>utimes</c> branch does (BL-1392, BL-1425).
    /// </remarks>
    private async Task StampOutputFileTimeAsync(
        CommandLineOptions options,
        string outputFile,
        long sourceLastWriteUnixSeconds)
    {
        string? cappedWarning = null;
        if (runsOnWindows)
        {
            (sourceLastWriteUnixSeconds, cappedWarning) = CapToWindowsFileTime(sourceLastWriteUnixSeconds);
        }

        if (cappedWarning is not null && !options.Silent)
        {
            await WriteErrorLineAsync(cappedWarning).ConfigureAwait(false);
        }

        if (!outputFileTimeSetter.TrySetLastWriteUnixSeconds(outputFile, sourceLastWriteUnixSeconds, out int errorCode, out FileTimeFailedStep failedStep)
            && !options.Silent)
        {
            await WriteErrorLineAsync(FileTimeFailureWarning(outputFile, sourceLastWriteUnixSeconds, errorCode, failedStep))
                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Gives the platform's <see cref="RemoteTimeFailureWarning" /> line: on Windows the
    /// <c>CreateFile</c> form when the file did not open and the <c>SetFileTime</c> form when
    /// it opened but refused the time (BL-1453), the POSIX <c>strerror</c> form elsewhere (BL-1433).
    /// </summary>
    /// <param name="outputFile">The <c>-o</c> file.</param>
    /// <param name="sourceLastWriteUnixSeconds">The time that could not be set, in Unix seconds.</param>
    /// <param name="errorCode">The Win32 error code on Windows, <c>utimes</c>'s <c>errno</c> elsewhere.</param>
    /// <param name="failedStep">Whether opening the file or setting its time failed.</param>
    /// <returns>The warning line.</returns>
    private string FileTimeFailureWarning(string outputFile, long sourceLastWriteUnixSeconds, int errorCode, FileTimeFailedStep failedStep)
    {
        if (!runsOnWindows)
        {
            return RemoteTimeFailureWarning.ForPosix(sourceLastWriteUnixSeconds, outputFile, errorCode, errorNumbers);
        }

        return failedStep == FileTimeFailedStep.SetTime
            ? RemoteTimeFailureWarning.ForWindowsStamp(sourceLastWriteUnixSeconds, errorCode)
            : RemoteTimeFailureWarning.ForWindowsOpen(sourceLastWriteUnixSeconds, errorCode);
    }

    /// <summary>
    /// Caps an <c>-R</c> time to the range curl 8.21.0 sets on a Windows file.
    /// </summary>
    /// <param name="unixSeconds">The source's time in Unix seconds.</param>
    /// <returns>The time to set, and the capping warning to print, or <see langword="null" /> when it was in range.</returns>
    private static (long UnixSeconds, string? Warning) CapToWindowsFileTime(long unixSeconds) => unixSeconds switch
    {
        < WindowsMinimumFileTimeUnixSeconds => (WindowsMinimumFileTimeUnixSeconds, FileTimeCappedToMinimumWarning),
        > WindowsMaximumFileTimeUnixSeconds => (WindowsMaximumFileTimeUnixSeconds, FileTimeCappedToMaximumWarning),
        _ => (unixSeconds, null),
    };

    /// <summary>Whether <paramref name="outputFile" /> is the Windows null device, on which curl stores nothing (STD-561).</summary>
    private bool DiscardsToWindowsNullDevice(string outputFile) =>
        runsOnWindows && WindowsNullDevice.IsNamedBy(outputFile, Directory.Exists);

    /// <summary>
    /// Stores <c>--xattr</c>'s attributes on <paramref name="outputFile" /> after a successful
    /// transfer that opened it, as curl 8.21.0's <c>fwrite_xattr</c> does: the URL as typed,
    /// normalised and without credentials, the <c>Referer</c> sent and the reply's content type
    /// (<see cref="OutputFileExtendedAttributes" />). A failure prints curl's warning unless
    /// <c>-s</c> was given; the transfer's exit code is unchanged either way.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="writer">Sets each attribute.</param>
    /// <param name="outputFile">The <c>-o</c> / <c>-O</c> file.</param>
    /// <param name="url">The transfer's URL.</param>
    /// <param name="completed">The transfer's result, whose report holds the referer and content type.</param>
    /// <returns>A task that completes when the attributes are set or the warning written.</returns>
    private async Task WriteExtendedAttributesAsync(
        CommandLineOptions options,
        IExtendedAttributeWriter writer,
        string outputFile,
        CurlUrl url,
        TransferResult completed)
    {
        IReadOnlyList<KeyValuePair<string, string>> attributes = OutputFileExtendedAttributes.For(
            UrlEffective.Normalize(url.OriginalString, QueryUrl.KeepsPathAsIs(options)),
            completed.Report?.Referer ?? options.Referer,
            completed.Report?.ContentType);
        if (OutputFileExtendedAttributes.Write(writer, outputFile, attributes) is { } warning && !options.Silent)
        {
            await WriteErrorLineAsync(warning).ConfigureAwait(false);
        }
    }
}
