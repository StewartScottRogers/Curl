using Curl.Extended.Protocol.S3.Signing;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3.Client;

/// <summary>
/// Refuses, before any connection, an <c>s3://</c> upload or delete whose URL query is not one the Amazon S3 API reference
/// defines for that method on an object (ADR-1819). A service that does not know a query, or knows it only for another
/// method, takes the request as a plain PutObject or DeleteObject, which replaces or deletes the object itself. Names are
/// compared with their case, as S3 does: <c>?Tagging</c> is not <c>?tagging</c>.
/// </summary>
internal static class S3WriteQueryRefusal
{
    // PutObjectTagging, PutObjectAcl, PutObjectRetention and PutObjectLegalHold.
    private static readonly string[] UploadedSubResources = ["tagging", "acl", "retention", "legal-hold"];

    // DeleteObjectTagging.
    private static readonly string[] DeletedSubResources = ["tagging"];

    // The parameters of a presigned URL's older signature (Signature Version 2), and the operation name the AWS SDKs add.
    private static readonly string[] SelectNothing = ["AWSAccessKeyId", "Signature", "Expires", "x-id"];

    /// <summary>Throws unless <paramref name="query"/> names nothing, one sub-resource document (with an optional <c>versionId</c>), or a part of a multipart upload (<c>partNumber</c> and <c>uploadId</c>).</summary>
    /// <param name="query">The URL's query parameters, percent-decoded.</param>
    /// <exception cref="S3TransferException">Exit 4 for any other query.</exception>
    internal static void RefuseUnknownUploadQuery(IReadOnlyList<KeyValuePair<string, string>> query) =>
        RefuseUnless(query, selectors => NamesASubResource(selectors, UploadedSubResources) || HoldsExactly(selectors, ["partNumber", "uploadId"]), "an upload, which writes the object");

    /// <summary>Throws unless <paramref name="query"/> names nothing, a <c>versionId</c>, the tags (with an optional <c>versionId</c>), or an <c>uploadId</c> to abort.</summary>
    /// <param name="query">The URL's query parameters, percent-decoded.</param>
    /// <exception cref="S3TransferException">Exit 4 for any other query.</exception>
    internal static void RefuseUnknownDeleteQuery(IReadOnlyList<KeyValuePair<string, string>> query) =>
        RefuseUnless(query, selectors => IsVersionId(selectors) || NamesASubResource(selectors, DeletedSubResources) || HoldsExactly(selectors, ["uploadId"]), "-X DELETE, which could delete the object");

    private static void RefuseUnless(IReadOnlyList<KeyValuePair<string, string>> query, Func<List<KeyValuePair<string, string>>, bool> isDefined, string refusedOn)
    {
        List<KeyValuePair<string, string>> selectors = [.. query.Where(parameter => !SelectsNothing(parameter.Key))];
        if (selectors.Count > 0 && !isDefined(selectors))
        {
            throw new S3TransferException(CurlExitCode.NotBuiltIn, $"s3:// does not support ?{string.Join('&', selectors.Select(TextOf))} on {refusedOn}");
        }
    }

    // x-amz- names are a presigned URL's signature and the request headers it carries; only the copy source changes what is written.
    private static bool SelectsNothing(string name) =>
        SelectNothing.Contains(name)
        || (name.StartsWith("x-amz-", StringComparison.OrdinalIgnoreCase) && !name.StartsWith("x-amz-copy-source", StringComparison.OrdinalIgnoreCase));

    private static bool NamesASubResource(List<KeyValuePair<string, string>> selectors, string[] subResources)
    {
        List<KeyValuePair<string, string>> others = [.. selectors.Where(selector => !(subResources.Contains(selector.Key) && selector.Value.Length == 0))];
        return others.Count == selectors.Count - 1 && (others.Count == 0 || IsVersionId(others));
    }

    // Each name once and with a value: MinIO ignores an empty one and acts on the object.
    private static bool HoldsExactly(List<KeyValuePair<string, string>> selectors, string[] names) =>
        selectors.Count == names.Length && names.All(name => selectors.Exists(selector => selector.Key == name && selector.Value.Length > 0));

    // The all-zero UUID is no version S3 lists; MinIO reads it as the object's null version, so it deletes the object.
    private static bool IsVersionId(List<KeyValuePair<string, string>> selectors) =>
        HoldsExactly(selectors, ["versionId"]) && !(Guid.TryParse(selectors[0].Value, out Guid version) && version == Guid.Empty);

    private static string TextOf(KeyValuePair<string, string> parameter) =>
        S3UriEncoder.Encode(parameter.Key) + (parameter.Value.Length == 0 ? string.Empty : "=" + S3UriEncoder.Encode(parameter.Value));
}
