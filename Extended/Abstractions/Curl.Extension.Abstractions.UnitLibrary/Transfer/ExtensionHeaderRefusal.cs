using System.Buffers;

using Curl.Protocol.Abstractions;

namespace Curl.Extension.Abstractions.Transfer;

/// <summary>
/// Refuses a CR, LF or NUL in any request header an extension adds (BL-7512), however it adds it, so that no value of a server, a
/// file or a cache can end a header line and start another, or a second request. Checked here, between the last hook and curl's
/// handler, so a new extension gets it without asking; a header the user gave is left as curl leaves it.
/// </summary>
internal static class ExtensionHeaderRefusal
{
    private static readonly SearchValues<char> LineBreakers = SearchValues.Create("\r\n\0");

    /// <summary>
    /// The failure to end the transfer with when <paramref name="sent" /> holds a header or bearer token with CR, LF or NUL that
    /// <paramref name="asked" /> did not, or <see langword="null" /> when it may be sent.
    /// </summary>
    public static TransferResult? Of(ITransferContext asked, ITransferContext sent)
    {
        if (sent.Http is not { } http)
        {
            return null;
        }

        HashSet<string?> given = [.. asked.Http?.Headers ?? [], asked.Http?.BearerToken];
        IEnumerable<string?> values = [.. http.Headers, .. http.AuthProbeHeaders ?? [], http.BearerToken];
        return AnyBreaksALine(values.Where(value => !given.Contains(value))) ? Failure() : null;
    }

    /// <summary>A signer that throws <see cref="ExtensionHeaderRefusedException" /> when <paramref name="signer" /> adds such a header.</summary>
    public static RequestHeadersSigner Guarding(RequestHeadersSigner signer) => (method, url, headers) =>
    {
        IReadOnlyList<string> signed = signer(method, url, headers);
        return AnyBreaksALine(signed.Except(headers)) ? throw new ExtensionHeaderRefusedException(Failure()) : signed;
    };

    private static bool AnyBreaksALine(IEnumerable<string?> values) =>
        values.Any(value => value.AsSpan().ContainsAny(LineBreakers));

    // The value is not repeated: it may be a credential.
    private static TransferResult Failure() =>
        TransferResult.Failure(CurlExitCode.WeirdServerReply, "A request header an extension added holds a CR, LF or NUL; nothing was sent");
}
