using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Creates the directories <c>--create-dirs</c> makes for an output file, tells whether an
/// output file <c>--skip-existing</c> would skip is already there, and deletes the output file
/// of a transfer <c>--remove-on-error</c> saw fail, and opens an output file whose name holds an
/// argument byte that is not valid UTF-8 under its raw bytes. The seam that keeps them off the disk in tests.
/// </summary>
internal interface IOutputPaths
{
    /// <summary>
    /// Makes sure <paramref name="path" /> exists, creating it as a directory when nothing is
    /// there, as curl's <c>mkdir</c> taking <c>EEXIST</c> as success does.
    /// </summary>
    /// <param name="path">The directory.</param>
    /// <param name="errorNumber">
    /// Zero when it succeeded; otherwise the failure as the C runtime's <c>errno</c>, which picks
    /// curl's message (<see cref="DirectoryCreationFailure" />), <c>EACCES</c> letting the next
    /// directory be tried.
    /// </param>
    /// <returns>
    /// <see langword="true" /> when something already existed there or the directory was
    /// created; <see langword="false" /> when it could not be created.
    /// </returns>
    bool TryCreateDirectory(string path, out int errorNumber);

    /// <summary>
    /// Tells whether anything, a file or a directory, is at <paramref name="path" />, as curl's
    /// <c>stat</c> succeeding does.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns><see langword="true" /> when something is there.</returns>
    bool Exists(string path);

    /// <summary>
    /// Tells whether <paramref name="path" /> names something other than a regular file or a directory - a named pipe,
    /// a device, a socket - which curl's <c>stat</c> sizes as 0 and whose <c>ftruncate</c> fails. Always
    /// <see langword="false" /> on Windows, where the check is not made (BL-6238).
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns><see langword="true" /> when something there is neither a regular file nor a directory.</returns>
    bool IsSpecialFile(string path);

    /// <summary>
    /// Deletes the <c>--remove-on-error</c> output file at <paramref name="path" /> when it is a
    /// regular file, as curl 8.21.0's <c>stat</c>, <c>S_ISREG</c> and <c>unlink</c> do.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <returns>
    /// <see cref="OutputFileRemoval.Removed" /> when the file is gone;
    /// <see cref="OutputFileRemoval.NotRegularFile" /> off Windows when no regular file was there
    /// (<c>/dev/null</c>, a directory, nothing); <see cref="OutputFileRemoval.Failed" /> when it
    /// could not be deleted, and on Windows when no file was there (<c>NUL</c>, a directory, nothing).
    /// </returns>
    OutputFileRemoval RemoveFile(string path);

    /// <summary>
    /// Opens for writing the output file named by NUL-terminated raw bytes, for a name holding an
    /// argument byte that is not valid UTF-8 (<see cref="RawByteFileName" />, CGR-016, ADR-0920);
    /// <see langword="null" /> when every name opens through the runner's <see cref="IFileSystem" />,
    /// as on Windows and in tests (BL-4042).
    /// </summary>
    Func<byte[], FileWriteMode, UnixFileMode, FileOpenResult>? OpenUnderRawBytes { get; }
}
