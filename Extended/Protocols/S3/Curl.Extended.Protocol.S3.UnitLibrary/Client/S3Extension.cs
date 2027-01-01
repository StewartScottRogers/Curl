using Curl.Extension.Abstractions.Description;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3.Client;

/// <summary>The <c>s3://</c> extension's description and handler factory (ADR-1090).</summary>
public static class S3Extension
{
    /// <summary>The size of each part of a multipart upload, and the size from which an upload is sent in parts: 8 MiB, the AWS CLI's default.</summary>
    internal const int DefaultPartSize = 8 * 1024 * 1024;

    /// <summary>Gets what <c>curl --extended-help</c> and <c>curl --ai-help extensions</c> say of it.</summary>
    public static ExtensionDescription Description { get; } = new(
        "s3",
        "Reads and writes Amazon S3 objects (and MinIO or R2) at s3://bucket/key (the host is the bucket, so a port is refused with exit 3; AWS_ENDPOINT_URL names another server), signed with SigV4: a key downloads the object, -T uploads it (in 8 MiB parts from 8 MiB, larger ones when a file would need more than 10,000), -X DELETE deletes it (DeleteObject; a bucket URL is refused), an empty key or one ending in / lists the keys under it, one per line with control characters written \\xHH (a backslash that would read as such as \\x5C), and a ?query goes to S3 too (?prefix=logs/ narrows a list, ?max-keys=1 limits a page, -T to ?tagging sets the tags; an upload with a query is one PUT, so 8 MiB or more is refused with exit 4; so is any query but ?tagging, ?acl, ?retention, ?legal-hold or ?partNumber=N&uploadId=ID on -T, and any but ?versionId=ID, ?tagging or ?uploadId=ID on -X DELETE, since it could replace or delete the object; a presigned URL's parameters are sent); --user ACCESS:SECRET or AWS_ACCESS_KEY_ID and AWS_SECRET_ACCESS_KEY sign, AWS_REGION picks the region and AWS_ENDPOINT_URL another service. An s3:// URL uses s3_proxy, else https_proxy or HTTPS_PROXY, else ALL_PROXY, as wss:// does (ADR-1297). With --ssl-reqd an http:// endpoint is refused with exit 64.",
        ["s3"],
        [],
        new Uri("https://docs.aws.amazon.com/AmazonS3/latest/API/Welcome.html"));

    /// <summary>Creates the handler over curl's connector, reading the AWS settings from the run's environment, else the process's.</summary>
    /// <param name="services">Curl's connection services.</param>
    /// <returns>The handler.</returns>
    public static IProtocolHandler CreateHandler(ProtocolHandlerServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return new S3ProtocolHandler(services.Connector, services.ReadEnvironmentVariable ?? Environment.GetEnvironmentVariable, DefaultPartSize);
    }
}
