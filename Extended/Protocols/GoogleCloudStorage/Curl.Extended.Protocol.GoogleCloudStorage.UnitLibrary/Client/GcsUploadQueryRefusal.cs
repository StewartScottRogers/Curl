using Curl.Extended.Protocol.GoogleCloudStorage.Signing;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.GoogleCloudStorage.Client;

/// <summary>
/// Refuses, before any connection, a <c>gs://</c> upload whose URL query is not one the Cloud Storage XML API reference
/// defines for a PUT to an object (ADR-1820). A service that does not know a query takes the request as a plain PUT Object,
/// which replaces the object itself. Names are compared with their case: <c>?ACL</c> is not <c>?acl</c>.
/// </summary>
internal static class GcsUploadQueryRefusal
{
    // "Set object ACLs" and "Set object retention" act on a version; "Compose object" writes the object from others.
    private static readonly string[] VersionedSubResources = ["acl", "retention"];

    // The billed project, and the parameters of a signed URL's older signature (Version 2, in Google's and Amazon's names).
    private static readonly string[] SelectNothing = ["userProject", "GoogleAccessId", "AWSAccessKeyId", "Signature", "Expires"];

    // The signature and request headers a signed URL carries (Version 4, in Google's and Amazon's names).
    private static readonly string[] HeaderPrefixes = ["x-goog-", "x-amz-"];

    /// <summary>Throws unless <paramref name="query"/> names nothing, one sub-resource document (with an optional <c>generation</c>), a composition, a part of a multipart upload (<c>partNumber</c> and <c>uploadId</c>), or a resumable upload (<c>upload_id</c>).</summary>
    /// <param name="query">The URL's query parameters, percent-decoded.</param>
    /// <exception cref="GcsTransferException">Exit 4 for any other query.</exception>
    internal static void RefuseUnknownUploadQuery(IReadOnlyList<KeyValuePair<string, string>> query)
    {
        List<KeyValuePair<string, string>> selectors = [.. query.Where(parameter => !SelectsNothing(parameter.Key))];
        if (selectors.Count > 0 && !IsDefinedForPut(selectors))
        {
            throw new GcsTransferException(CurlExitCode.NotBuiltIn, $"gs:// does not support ?{string.Join('&', selectors.Select(TextOf))} on an upload, which writes the object");
        }
    }

    // Of the headers a signed URL can carry, only the copy source changes what is written.
    private static bool SelectsNothing(string name) =>
        SelectNothing.Contains(name)
        || HeaderPrefixes.Any(prefix =>
            name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && !name.StartsWith(prefix + "copy-source", StringComparison.OrdinalIgnoreCase));

    private static bool IsDefinedForPut(List<KeyValuePair<string, string>> selectors) =>
        NamesAVersionedSubResource(selectors)
        || IsComposition(selectors)
        || HoldsExactly(selectors, ["partNumber", "uploadId"])
        || HoldsExactly(selectors, ["upload_id"]);

    private static bool IsComposition(List<KeyValuePair<string, string>> selectors) =>
        selectors.Count == 1 && selectors[0].Key == "compose" && selectors[0].Value.Length == 0;

    private static bool NamesAVersionedSubResource(List<KeyValuePair<string, string>> selectors)
    {
        List<KeyValuePair<string, string>> others = [.. selectors.Where(selector => !(VersionedSubResources.Contains(selector.Key) && selector.Value.Length == 0))];
        return others.Count == selectors.Count - 1 && (others.Count == 0 || HoldsExactly(others, ["generation"]));
    }

    // Each name once and with a value, so a script's unset variable never turns the request into a plain write.
    private static bool HoldsExactly(List<KeyValuePair<string, string>> selectors, string[] names) =>
        selectors.Count == names.Length && names.All(name => selectors.Exists(selector => selector.Key == name && selector.Value.Length > 0));

    private static string TextOf(KeyValuePair<string, string> parameter) =>
        GcsUriEncoder.Encode(parameter.Key) + (parameter.Value.Length == 0 ? string.Empty : "=" + GcsUriEncoder.Encode(parameter.Value));
}
