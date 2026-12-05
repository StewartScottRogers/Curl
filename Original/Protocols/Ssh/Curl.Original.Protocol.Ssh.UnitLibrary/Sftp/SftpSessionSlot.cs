using Curl.Protocol.Abstractions;
using Curl.Ssh;
using Curl.Ssh.Transport;

namespace Curl.Original.Protocol.Ssh.Sftp;

/// <summary>
/// The SFTP session one SSH connection carries and the home directory its <c>REALPATH .</c>
/// found, kept from one transfer to the next as curl 8.22.0 keeps both on a reused
/// connection (CGR-130, ADR-0865): the first transfer starts the session and asks for the
/// home directory, and every later one uses them as they are.
/// </summary>
/// <remarks>
/// A slot that keeps the session for the connection leaves its channel open at each
/// transfer's end (<see cref="SftpSession.DefersChannelClose" />) and sends no close at all:
/// the connection's <c>DISCONNECT</c> ends it, as libssh2 does (BL-5280); any other slot lets each transfer close it as before.
/// </remarks>
/// <param name="keepsSession">Whether the session outlives the transfer that started it.</param>
internal sealed class SftpSessionSlot(bool keepsSession)
{
    private static readonly byte[] HomeDirectoryPath = "."u8.ToArray();

    private SftpSession? session;

    private byte[]? homeDirectory;

    /// <summary>
    /// Gets or sets what runs once the session is ready - started now, or kept from an earlier
    /// transfer - so the transfer clock can stamp <c>%{time_pretransfer}</c> after curl's
    /// <c>SSH_SFTP_INIT</c> (BL-6406).
    /// </summary>
    internal Action? SessionReady { get; set; }

    /// <summary>Initializes a new instance of the <see cref="SftpSessionSlot" /> class whose session ends with its transfer.</summary>
    internal SftpSessionSlot()
        : this(keepsSession: false)
    {
    }

    /// <summary>
    /// Gets the session, starting it - curl's <c>SSH_SFTP_INIT</c> - when the slot has none yet.
    /// </summary>
    /// <param name="transport">The transport, after the user is authenticated.</param>
    /// <param name="trace">Where the state change goes.</param>
    /// <param name="cancellationToken">Cancels the start.</param>
    /// <returns>The session.</returns>
    /// <exception cref="SshTransferException">The session could not start (<see cref="SftpSession.StartAsync" />).</exception>
    internal async ValueTask<SftpSession> StartAsync(SshTransport transport, SshStateTrace trace, CancellationToken cancellationToken)
    {
        if (session is null)
        {
            trace.Enter("SSH_SFTP_INIT");
            session = await SftpSession.StartAsync(transport, cancellationToken).ConfigureAwait(false);
            session.DefersChannelClose = keepsSession;
        }

        SessionReady?.Invoke();
        return session;
    }

    /// <summary>
    /// Gets the home directory, asking with <c>REALPATH .</c> - curl's <c>SSH_SFTP_REALPATH</c> -
    /// when the slot has not asked yet.
    /// </summary>
    /// <param name="started">The session <see cref="StartAsync" /> gave.</param>
    /// <param name="trace">Where the state change goes.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The home directory, as the server sent its bytes.</returns>
    /// <exception cref="SshTransferException">The server answered with a status, or the connection broke (exit 79).</exception>
    internal async ValueTask<byte[]> HomeDirectoryAsync(SftpSession started, SshStateTrace trace, CancellationToken cancellationToken)
    {
        if (homeDirectory is { } known)
        {
            return known;
        }

        trace.Enter("SSH_SFTP_REALPATH");
        homeDirectory = await SshConnectionFailure.ReportAsSshLayerErrorAsync(
            () => started.RealPathAsync(HomeDirectoryPath, cancellationToken)).ConfigureAwait(false);
        return homeDirectory;
    }

    /// <summary>
    /// Gets <paramref name="result" /> with the home directory reported as
    /// <c>%{ftp_entry_path}</c>, which curl keeps from <c>REALPATH .</c> whether or not the
    /// transfer then fails; the result as it is while the slot has found no home directory.
    /// </summary>
    /// <param name="result">A transfer's outcome.</param>
    /// <returns>The outcome with what the slot knows.</returns>
    internal TransferResult ReportingEntryPath(TransferResult result) =>
        homeDirectory is { } known ? SftpFileDownload.ReportingEntryPath(result, known) : result;
}
