using System.Xml.Linq;

namespace Curl.Extended.Protocol.S3.Xml;

/// <summary>
/// The <c>CompleteMultipartUploadResult</c> body of the Amazon S3 API reference "CompleteMultipartUpload", the only answer that
/// means the object exists: S3 sends 200 OK before it knows whether the upload can be completed.
/// </summary>
/// <param name="Key">The object's key, or <see langword="null" /> when the server did not name it.</param>
internal sealed record S3CompleteMultipartUploadResult(string? Key)
{
    /// <summary>Reads <paramref name="xml" /> as the completed upload, after the white space S3 may send first to keep the connection open.</summary>
    /// <param name="xml">The response body.</param>
    /// <returns>The completed upload, or why the body could not be read.</returns>
    public static S3XmlParseResult<S3CompleteMultipartUploadResult> Parse(string xml) =>
        S3XmlBody.Parse(xml.TrimStart(), "CompleteMultipartUploadResult", ReadResult);

    private static S3CompleteMultipartUploadResult ReadResult(XElement root) => new(S3XmlBody.OptionalText(root, "Key"));
}
