namespace Curl.Extension.HttpCache;

/// <summary>
/// How the transfer decodes the body it stores (EXT-243, ADR-1741): <c>--compressed</c>, <c>--tr-encoding</c> and the
/// content and transfer decoding <c>--raw</c> turns off. The directory holds the body as it was written, so a response
/// written under one set of these is not served to a request under another.
/// </summary>
internal static class ContentDecodingIdentity
{
    /// <summary>
    /// The decoding settings that differ from the default, one labelled line each, as key material for
    /// <see cref="CacheKey"/>; <see langword="null" /> when none does, so a default request keys as it did before.
    /// </summary>
    /// <param name="http">The transfer's HTTP request options.</param>
    public static string? MaterialOf(HttpRequestOptions http)
    {
        string?[] lines =
        [
            http.Compressed ? "decoding.compressed=" + http.AcceptEncoding : null,
            Flag("tr-encoding", http.TransferEncoding),
            Flag("raw-content", http.PassesContentCoding),
            Flag("raw-transfer", http.PassesTransferCoding),
        ];
        var present = lines.OfType<string>().ToArray();
        return present.Length == 0 ? null : string.Join('\n', present);
    }

    private static string? Flag(string label, bool isSet) => isSet ? "decoding." + label : null;
}
