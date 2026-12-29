using System.Text;
using Curl.Protocol.Abstractions;
using Curl.Ssh;

namespace Curl.Original.Protocol.Ssh.Sftp;

/// <summary>
/// Makes the directories of a remote path for <c>--ftp-create-dirs</c> as curl 8.24.0's
/// <c>SSH_SFTP_CREATE_DIRS</c> states do, for an upload's failed open and a listing's
/// failed <c>OPENDIR</c> alike (BL-6805): one <c>MKDIR</c> for every slash after the first,
/// from the root down, each after curl's <c>SFTP: creating directory</c> line.
/// </summary>
/// <param name="events">Where each <c>SFTP: creating directory</c> line is reported.</param>
internal sealed class SftpMissingDirectories(ITransferEvents events)
{
    // The MKDIR statuses curl goes on past, as measured: OK, permission denied, failure
    // and file already exists.
    private static readonly uint[] MakeDirectoryStatusesPassed = [SftpStatusCode.Ok, 3, 4, 11];

    /// <summary>
    /// Makes every directory of <paramref name="path" />, one <c>MKDIR</c> for each slash after the first.
    /// </summary>
    /// <param name="session">The SFTP session.</param>
    /// <param name="path">The remote path; a directory's own path ends with a slash, a file's does not.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <exception cref="SshTransferException">A <c>MKDIR</c> failed with a status curl does not go on past (<see cref="SftpStatusFailures.RequestFailed" />).</exception>
    internal async ValueTask CreateAsync(SftpSession session, byte[] path, CancellationToken cancellationToken)
    {
        for (int index = 1; index < path.Length; index++)
        {
            if (path[index] == (byte)'/')
            {
                await MakeDirectoryAsync(session, path[..index], cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async ValueTask MakeDirectoryAsync(SftpSession session, byte[] directory, CancellationToken cancellationToken)
    {
        events.ReportInfo(SshInfoLines.CreatingDirectory(Encoding.UTF8.GetString(directory)));
        uint status = await session.MakeDirectoryAsync(directory, cancellationToken).ConfigureAwait(false);
        if (!MakeDirectoryStatusesPassed.Contains(status))
        {
            throw SftpStatusFailures.RequestFailed(status);
        }
    }
}
