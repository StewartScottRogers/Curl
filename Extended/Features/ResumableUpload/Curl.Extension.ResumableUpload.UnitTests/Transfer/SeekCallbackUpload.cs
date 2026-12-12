using Curl.Protocol.Abstractions;

namespace Curl.Extension.ResumableUpload.Transfer;

/// <summary>
/// An upload that answers <see cref="Stream.CanSeek" /> and rewinds through <see cref="IUploadRewinder" />, as a library
/// caller's read callback with a declared length does: <paramref name="rewindFailure" /> stands for a seek callback that
/// cannot seek, which fails every move back, the rewind to the start included.
/// </summary>
/// <param name="content">What it gives.</param>
/// <param name="rewindFailure">The message every move back fails with, or <see langword="null" /> when it moves.</param>
internal sealed class SeekCallbackUpload(byte[] content, string? rewindFailure) : MemoryStream(content), IUploadRewinder
{
    /// <summary>Gets how many times it was rewound to its start.</summary>
    public int Rewinds { get; private set; }

    public bool HasBeenRead => Position > 0;

    public override long Position
    {
        get => base.Position;
        set
        {
            if (value < base.Position && rewindFailure is not null)
            {
                throw new IOException(rewindFailure);
            }

            base.Position = value;
        }
    }

    public string? RewindToStart()
    {
        Rewinds++;
        return rewindFailure;
    }
}
