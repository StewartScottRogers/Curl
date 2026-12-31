using System.Globalization;
using System.Text;
using Curl.Extension.Abstractions;

namespace Curl.Extended.Protocol.Memcached.Url;

/// <summary>
/// The one command a <c>memcached://</c> URL names: <c>/command[/key[/number]]</c>, each segment percent-decoded, with
/// <c>exptime</c> and <c>flags</c> in the query. A URL that names none, or has a bad key, number or query, is exit 3 to its caller, with nothing sent.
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

    /// <summary>The refusal of a path that does not name a command with as many segments as it takes.</summary>
    internal const string NoCommandFound = "No memcached command found in the URL";

    /// <summary>Gives the command the URL names, or <see langword="null"/> when the URL is malformed.</summary>
    /// <param name="absolutePath">The URL's path, still percent-encoded.</param>
    /// <param name="query">The URL's query without its <c>?</c>, or <see langword="null"/>.</param>
    /// <param name="refusal">What is wrong with the URL; empty when a command is given.</param>
    internal static MemcachedUrlCommand? Parse(string absolutePath, string? query, out string refusal)
    {
        string[] segments = absolutePath.TrimStart('/').Split('/');
        MemcachedCommandShape? shape = MemcachedCommandShape.Of(Encoding.UTF8.GetString(UrlPercentDecoding.BytesOf(segments[0])));
        if (shape is null || segments.Length != shape.PathParts + 1)
        {
            refusal = NoCommandFound;
            return null;
        }

        return MemcachedQuery.Read(query, shape, out refusal) is { } options ? WithParts(shape, segments, options, out refusal) : null;
    }

    /// <summary>Gives the command with the key and the number its path holds, or <see langword="null" /> when either is bad.</summary>
    private static MemcachedUrlCommand? WithParts(MemcachedCommandShape shape, string[] segments, MemcachedQuery options, out string refusal)
    {
        byte[] key = shape.PathParts > 0 ? UrlPercentDecoding.BytesOf(segments[1]) : [];
        ulong? amount = shape.PathParts > 1 ? AmountOf(segments[2]) : 0;
        refusal = RefusalOfParts(shape, key, amount);
        return refusal.Length == 0
            ? new MemcachedUrlCommand(shape, key, amount.GetValueOrDefault(), options.ExpTime ?? 0, options.Flags ?? 0)
            : null;
    }

    private static string RefusalOfParts(MemcachedCommandShape shape, byte[] key, ulong? amount)
    {
        if (shape.PathParts > 0 && !IsKey(key))
        {
            return $"The memcached key in the URL is not 1 to {MaximumKeyLength} bytes without spaces or control characters";
        }

        return amount is null ? $"The number for the memcached command {shape.Name} is not a whole number from 0 to {ulong.MaxValue}" : string.Empty;
    }

    private static ulong? AmountOf(string segment) =>
        ulong.TryParse(Encoding.UTF8.GetString(UrlPercentDecoding.BytesOf(segment)), NumberStyles.None, CultureInfo.InvariantCulture, out ulong amount)
            ? amount
            : null;

    /// <summary>Whether the bytes are a cache key: 1 to 250 bytes, none a space or an ASCII control character.</summary>
    private static bool IsKey(byte[] key) =>
        key.Length is > 0 and <= MaximumKeyLength && !key.Any(value => value <= ' ' || value == 0x7F);
}
