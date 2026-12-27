using Curl.Extended.Protocol.Syslog.Message;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.Client;

/// <summary>The texts a transfer sends, one for each message: the lines of <c>-T</c>'s upload, or <c>-d</c>'s data.</summary>
internal sealed class SyslogTexts
{
    private readonly SyslogUploadLineReader? lines;
    private byte[]? data;

    private SyslogTexts(SyslogUploadLineReader? lines, byte[]? data)
    {
        this.lines = lines;
        this.data = data;
    }

    /// <summary>Gives a transfer's texts.</summary>
    /// <param name="context">The transfer.</param>
    /// <returns>The texts.</returns>
    /// <exception cref="SyslogException">The transfer has neither <c>-T</c> nor <c>-d</c> (exit 2).</exception>
    public static SyslogTexts Of(ITransferContext context)
    {
        if (context.Upload is { } upload)
        {
            return new SyslogTexts(new SyslogUploadLineReader(upload), data: null);
        }

        return context.PostData is { } postData
            ? new SyslogTexts(lines: null, postData.ToArray())
            : throw new SyslogException(CurlExitCode.FailedInit, $"{context.Url.Scheme}:// has nothing to send: give -d <text> or -T <file>");
    }

    /// <summary>Gives the next text, or <see langword="null" /> when none is left.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The text.</returns>
    /// <exception cref="SyslogException">The upload cannot be read (exit 26), or has a line too long (exit 55).</exception>
    public async ValueTask<byte[]?> NextAsync(CancellationToken cancellationToken)
    {
        if (lines is null)
        {
            byte[]? only = data;
            data = null;
            return only;
        }

        try
        {
            return await lines.ReadLineAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            throw new SyslogException(CurlExitCode.ReadError, "Failed reading the upload");
        }
    }
}
