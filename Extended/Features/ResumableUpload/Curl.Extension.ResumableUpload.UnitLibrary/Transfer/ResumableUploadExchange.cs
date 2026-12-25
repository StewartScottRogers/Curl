using Curl.Protocol.Abstractions;

namespace Curl.Extension.ResumableUpload.Transfer;

/// <summary>One request of a resumable upload and its final response, the body read whole.</summary>
/// <param name="Method">The request's method.</param>
/// <param name="Uri">The URL the request went to.</param>
/// <param name="StatusCode">The final response's status code.</param>
/// <param name="Headers">The final response's header fields, in order.</param>
/// <param name="Head">The response head as curl's handler wrote it for <c>-i</c>: status line, fields and blank line.</param>
/// <param name="Body">The final response's body.</param>
internal sealed record ResumableUploadExchange(
    string Method, Uri Uri, int StatusCode, IReadOnlyList<KeyValuePair<string, string>> Headers, byte[] Head, byte[] Body)
{
    /// <summary>
    /// Gets the report of a 3xx response naming a target when <c>-L</c> asks for it to be followed, otherwise
    /// <see langword="null" />.
    /// </summary>
    public TransferReport? Redirect { get; init; }

    /// <summary>Gets a value indicating whether the status code is 2xx (RFC 9110 §15.3).</summary>
    public bool IsSuccess => StatusCode is >= 200 and < 300;

    /// <summary>Gets a value indicating whether the creation, append or offset retrieval was answered so that the server does not hold the whole upload.</summary>
    public bool LeavesUploadIncomplete { get; init; }

    /// <summary>Gets a value indicating whether the transfer ends here with none of the upload sent: a refused creation (EXT-260).</summary>
    public bool SentNoUploadBytes { get; init; }

    /// <summary>Finds a header field's value, its name compared case-insensitively.</summary>
    /// <param name="name">The field name.</param>
    /// <returns>The first field's value, or <see langword="null" /> when the response has none.</returns>
    public string? FindHeader(string name)
    {
        foreach (var (field, value) in Headers)
        {
            if (field.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        return null;
    }
}
