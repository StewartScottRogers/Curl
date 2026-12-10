namespace Curl.Console;

/// <summary>
/// Standard input redirected from a seekable file, for <c>-T -</c>: unlike a pipe it can be taken
/// back to its start, so an authentication retry after a 401 or 407 that read it resends the whole
/// file, as curl's seek callback (<c>lseek</c> of descriptor 0) lets curl do (STD-392, ADR-1579,
/// BL-6613). Reads go to the seekable stream from the first rewind on.
/// </summary>
/// <param name="standardInput">Standard input.</param>
/// <param name="seekable">Standard input as a stream that seeks; <paramref name="standardInput" /> itself when that does.</param>
internal sealed class RewindableStandardInputUploadStream(Stream standardInput, Stream seekable) : StandardInputUploadStream(standardInput), Curl.Protocol.Abstractions.IUploadRewinder
{
    /// <summary>The message curl's failed seek of standard input ends the transfer with.</summary>
    private const string SeekFailedMessage = "seek callback returned error 2";

    /// <summary>Whether <c>seekable</c> was opened for this upload rather than being standard input itself.</summary>
    private readonly bool ownsSeekable = !ReferenceEquals(standardInput, seekable);

    /// <inheritdoc />
    public string? RewindToStart()
    {
        try
        {
            seekable.Position = 0;
        }
        catch (Exception exception) when (exception is IOException or NotSupportedException)
        {
            return SeekFailedMessage;
        }

        Source = seekable;
        return null;
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing && ownsSeekable)
        {
            seekable.Dispose();
        }

        base.Dispose(disposing);
    }
}
