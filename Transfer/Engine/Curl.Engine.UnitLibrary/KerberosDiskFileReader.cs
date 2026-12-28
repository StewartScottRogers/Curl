using Curl.Kerberos;

using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Reads the hand-built Kerberos route's credential cache, keytab and <c>krb5.conf</c> files
/// from disk (ADR-0142). A file that cannot be read is treated as absent, as MIT's library
/// skips a <c>krb5.conf</c> it cannot open.
/// </summary>
internal sealed class KerberosDiskFileReader : IKerberosFileReader
{
    /// <summary>Lists a directory's files; a test puts a refusal here.</summary>
    internal Func<string, IEnumerable<string>> EnumerateFiles { get; init; } = Directory.EnumerateFiles;

    /// <summary>Opens a file for reading and closes it; a test puts a refusal here.</summary>
    internal Action<string> OpenAndClose { get; init; } = static path => PathAsGivenFiles.ForProcess.OpenRead(path).Dispose();

    /// <inheritdoc />
    public byte[]? ReadAllBytes(string path)
    {
        try
        {
            return PathAsGivenFiles.ForProcess.ReadAllBytes(path);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// The names of the files in <paramref name="path" />; <see langword="null" /> when there is no such
    /// directory, the user may not list it, or it goes while it is listed.
    /// </summary>
    /// <param name="path">The directory.</param>
    public IReadOnlyList<string>? ListFileNames(string path)
    {
        if (!PathAsGivenFiles.ForProcess.DirectoryExists(path))
        {
            return null;
        }

        try
        {
            return [.. EnumerateFiles(path).Select(Path.GetFileName).OfType<string>()];
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public bool IsReadRefused(string path)
    {
        try
        {
            if (PathAsGivenFiles.ForProcess.DirectoryExists(path))
            {
                _ = EnumerateFiles(path).Any();
            }
            else if (PathAsGivenFiles.ForProcess.FileExists(path))
            {
                OpenAndClose(path);
            }

            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }
}
