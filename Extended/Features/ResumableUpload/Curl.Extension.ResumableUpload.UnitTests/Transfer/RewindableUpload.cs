using Curl.Protocol.Abstractions;

namespace Curl.Extension.ResumableUpload.Transfer;

/// <summary>A non-seekable upload the redirect follower can still rewind, as a <c>curl_mime</c> reader with a seek callback is.</summary>
/// <param name="content">What it gives.</param>
internal sealed class RewindableUpload(byte[] content) : MemoryStream(content), IUploadRewinder
{
    public override bool CanSeek => false;

    public bool HasBeenRead => Position > 0;

    public string? RewindToStart()
    {
        Position = 0;
        return null;
    }
}
