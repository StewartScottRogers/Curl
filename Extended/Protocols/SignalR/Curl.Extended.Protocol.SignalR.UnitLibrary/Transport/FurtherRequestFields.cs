using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.SignalR.Transport;

/// <summary>
/// Signs the fields of a request after the transfer's first, so that a signature a hook made for the first one, such as a
/// <c>--dpop</c> proof, is made anew naming this one (ADR-1888).
/// </summary>
internal static class FurtherRequestFields
{
    private const string Separator = ": ";

    /// <summary>Gives <paramref name="fields"/> as the transfer's request signers sign them for one further request.</summary>
    /// <param name="context">The transfer the handler was given.</param>
    /// <param name="method">The request's method.</param>
    /// <param name="url">The request's URL.</param>
    /// <param name="fields">The fields curl's options add to the request.</param>
    /// <returns>The fields to send; the same values when no signer is on the transfer.</returns>
    public static IReadOnlyList<KeyValuePair<string, string>> SignedFor(
        ITransferContext context, string method, Uri url, IReadOnlyList<KeyValuePair<string, string>> fields) =>
        context.SignedHeadersFor(method, CurlUrl.Parse(url.AbsoluteUri), [.. fields.Select(field => field.Key + Separator + field.Value)])
            .Select(FieldOf)
            .ToList();

    private static KeyValuePair<string, string> FieldOf(string line)
    {
        int separator = line.IndexOf(Separator, StringComparison.Ordinal);
        return new(line[..separator], line[(separator + Separator.Length)..]);
    }
}
