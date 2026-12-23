using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ssh.Sftp;

/// <summary>
/// What a <c>-T</c> upload over SFTP is asked to do beyond sending its bytes.
/// </summary>
/// <param name="ConvertLineEndings">Whether <c>--crlf</c>, or <c>-B</c> off Windows, asked to send every line feed not already after a carriage return as a carriage-return line-feed pair.</param>
/// <param name="ResumeFrom">The <c>-C</c> offset, 0 when not resuming.</param>
/// <param name="ResumeFromRemoteSize">Whether <c>-C -</c> asked to resume from the size <c>STAT</c> gives the remote file.</param>
/// <param name="Append">Whether <c>-a</c> asked to append to the remote file.</param>
/// <param name="CreateDirectories">Whether <c>--ftp-create-dirs</c> asked to create the missing directories.</param>
/// <param name="CreateFileMode">The permission bits the open carries, curl's <c>--create-file-mode</c>; 0 opens with curl's default, 0644.</param>
internal sealed record SftpUploadOptions(long ResumeFrom, bool ResumeFromRemoteSize, bool Append, bool CreateDirectories, UnixFileMode CreateFileMode, bool ConvertLineEndings = false)
{
    /// <summary>
    /// Reads the options from the transfer's context; a negative <c>-C</c> offset counts as 0.
    /// </summary>
    /// <param name="context">The transfer's context.</param>
    /// <param name="convertsAsciiUploads">Whether <c>-B</c> converts line endings, as curl does everywhere but on Windows.</param>
    /// <returns>The options.</returns>
    internal static SftpUploadOptions From(ITransferContext context, bool convertsAsciiUploads = false) =>
        new(
            Math.Max(0, context.ResumeFrom ?? 0),
            context.ResumeUploadFromUnknownOffset,
            context.Append,
            context.FtpCreateDirectories,
            context.CreateFileMode,
            context.ConvertLineEndings || (context.UseAscii && convertsAsciiUploads));
}
