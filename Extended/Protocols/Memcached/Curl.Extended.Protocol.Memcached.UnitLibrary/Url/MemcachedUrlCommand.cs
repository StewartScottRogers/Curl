using System.Globalization;
using System.Text;
using Curl.Extension.Abstractions;

namespace Curl.Extended.Protocol.Memcached.Url;

/// <summary>
/// The one command a <c>memcached://</c> URL names: <c>/command[/key[/number]]</c>, each segment percent-decoded, with
/// <c>exptime</c> and <c>flags</c> in the query. A URL that names none is exit 3 to its caller, with nothing sent.
/// </summary>
/// <param name="Shape">The command and what it takes.</param>
/// <param name="Key">The cache key's bytes; empty for a command without one.</param>
/// <param name="Amount">What <c>incr</c> and <c>decr</c> add or take away; 0 for other commands.</param>
/// <param name="ExpTime">The expiration time, 0 when the query gives none.</param>
/// <param name="Flags">The flags, 0 when the query gives none.</param>
internal sealed record MemcachedUrlCommand(MemcachedCommandShape Shape, byte[] Key, ulong Amount, long ExpTime, uint Flags)
{
    /// <summary>The longest cache key protocol.txt allows.</summary>
    internal const int MaximumKeyLength = 250;

    /// <summary>Gives the command the URL names, or <see langword="null"/> when the URL is malformed.</summary>
    /// <param name="absolutePath">The URL's path, still percent-encoded.</param>
    /// <param name="query">The URL's query without its <c>?</c>, or <see langword="null"/>.</param>
    internal static MemcachedUrlCommand? Parse(string absolutePath, string? query)
    {
        string[] segments = absolutePath.TrimStart('/').Split('/');
        MemcachedCommandShape? shape = MemcachedCommandShape.Of(Encoding.UTF8.GetString(UrlPercentDecoding.BytesOf(segments[0])));
        if (shape is null || segments.Length != shape.PathParts + 1 || MemcachedQuery.Read(query, shape) is not { } options)
        {
            return null;
        }

        return WithParts(shape, segments, options);
    }

    /// <summary>Gives the command with the key and the number its path holds, or <see langword="null" /> when either is bad.</summary>
    private static MemcachedUrlCommand? WithParts(MemcachedCommandShape shape, string[] segments, MemcachedQuery options)
    {
        byte[] key = shape.PathParts > 0 ? UrlPercentDecoding.BytesOf(segments[1]) : [];
        ulong? amount = shape.PathParts > 1 ? AmountOf(segments[2]) : 0;
        return amount is { } number && (shape.PathParts == 0 || IsKey(key))
            ? new MemcachedUrlCommand(shape, key, number, options.ExpTime ?? 0, options.Flags ?? 0)
            : null;
    }

    private static ulong? AmountOf(string segment) =>
        ulong.TryParse(Encoding.UTF8.GetString(UrlPercentDecoding.BytesOf(segment)), NumberStyles.None, CultureInfo.InvariantCulture, out ulong amount)
            ? amount
            : null;

    /// <summary>Whether the bytes are a cache key: 1 to 250 bytes, none a space or an ASCII control character.</summary>
    private static bool IsKey(byte[] key) =>
        key.Length is > 0 and <= MaximumKeyLength && !key.Any(value => value <= ' ' || value == 0x7F);
}
