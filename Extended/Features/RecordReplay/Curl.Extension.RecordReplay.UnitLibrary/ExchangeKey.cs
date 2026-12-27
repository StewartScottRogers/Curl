using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Curl.Extension.RecordReplay;

/// <summary>
/// Names the request a transfer sends (ADR-1135 section 2): its method, and its key, the lowercase hexadecimal
/// SHA-256 of the Latin-1 line <c>&lt;method&gt; &lt;url&gt;</c> and an LF followed by the <c>-d</c> body bytes and then the <c>-T</c> upload's. A
/// <c>-r</c> or <c>-C</c> transfer adds the range it asks for to that line, so it is answered only by its own (ADR-1776).
/// </summary>
public static class ExchangeKey
{
    /// <summary>
    /// Gives the method the transfer sends: <c>-X</c>'s when given, else <c>HEAD</c> for <c>-I</c>, <c>POST</c> for
    /// a <c>-d</c> or <c>-F</c> body, <c>PUT</c> for <c>-T</c>, and <c>GET</c> otherwise.
    /// </summary>
    public static string MethodOf(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Http?.CustomMethod ?? ImpliedMethodOf(context);
    }

    /// <summary>
    /// Gives the range the transfer asks for, as the <c>Range</c> header writes it: <c>-C</c>'s when it resumes from
    /// an offset, else <c>-r</c>'s text, else <see langword="null" />.
    /// </summary>
    public static string? RangeOf(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.ResumeFrom > 0 ? "bytes=" + context.ResumeFrom.Value.ToString(CultureInfo.InvariantCulture) + "-"
            : context.RangeText is { } range ? "bytes=" + range
            : RangeFieldOf(context);
    }

    /// <summary>Gives the key of the request <paramref name="method" /> sends to <paramref name="url" /> with <paramref name="body" />, asking for <paramref name="range" /> when one is given.</summary>
    public static string For(string method, string url, ReadOnlySpan<byte> body, string? range = null)
    {
        return Convert.ToHexStringLower(SHA256.HashData([.. LineOf(method, url, range), .. body]));
    }

    /// <summary>
    /// Gives <see cref="For" />'s key with the bytes <paramref name="upload" /> holds from its position on after <paramref name="body" />,
    /// read a block at a time, and leaves <paramref name="upload" /> where it was.
    /// </summary>
    /// <param name="method">The request method.</param>
    /// <param name="url">The URL.</param>
    /// <param name="body">The <c>-d</c> body.</param>
    /// <param name="range">The range asked for, or <see langword="null" />.</param>
    /// <param name="upload">The <c>-T</c> upload, which must seek, or <see langword="null" />.</param>
    /// <param name="cancellationToken">Cancels the reading.</param>
    /// <returns>The key.</returns>
    public static async Task<string> ForAsync(string method, string url, ReadOnlyMemory<byte> body, string? range, Stream? upload, CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(LineOf(method, url, range));
        hash.AppendData(body.Span);
        if (upload is not null)
        {
            var start = upload.Position;
            var block = new byte[81920];
            int read;
            while ((read = await upload.ReadAsync(block, cancellationToken)) > 0)
            {
                hash.AppendData(block, 0, read);
            }

            upload.Position = start;
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    // A -H "Range: ..." asks for a part too, so its recording is not the whole resource's (EXT-306).
    private static string? RangeFieldOf(ITransferContext context) =>
        context.Http?.Headers.FirstOrDefault(header => header.StartsWith("Range:", StringComparison.OrdinalIgnoreCase)) is { } field
            ? field["Range:".Length..].Trim()
            : null;

    private static byte[] LineOf(string method, string url, string? range) =>
        Encoding.Latin1.GetBytes(method + " " + url + (range is null ? string.Empty : " " + range) + "\n");

    private static string ImpliedMethodOf(ITransferContext context) =>
        context.NoBody ? "HEAD"
        : SendsBody(context) ? "POST"
        : context.Upload is not null ? "PUT"
        : "GET";

    private static bool SendsBody(ITransferContext context) =>
        context.PostData is not null || context.PostWithoutData || context.Http?.Body is not null;
}
