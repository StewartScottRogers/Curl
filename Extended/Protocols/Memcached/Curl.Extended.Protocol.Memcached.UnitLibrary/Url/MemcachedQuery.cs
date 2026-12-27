using System.Globalization;
using System.Text;
using Curl.Extension.Abstractions;

namespace Curl.Extended.Protocol.Memcached.Url;

/// <summary>
/// The <c>exptime</c> and <c>flags</c> a URL's query gives. Keys are matched as written, values are percent-decoded,
/// and an empty element is passed over (ADR-1999).
/// </summary>
/// <param name="ExpTime">The expiration time, or <see langword="null"/> when the query gives none.</param>
/// <param name="Flags">The flags, or <see langword="null"/> when the query gives none.</param>
internal sealed record MemcachedQuery(long? ExpTime, uint? Flags)
{
    /// <summary>
    /// Reads <paramref name="query"/> for a command of <paramref name="shape"/>, or gives <see langword="null"/> when it
    /// holds a key the command does not take, a key twice, a value out of range, or lacks a needed <c>exptime</c>.
    /// </summary>
    internal static MemcachedQuery? Read(string? query, MemcachedCommandShape shape)
    {
        MemcachedQuery? read = ReadElements(query ?? string.Empty, shape);
        return shape.NeedsExpTime && read?.ExpTime is null ? null : read;
    }

    private static MemcachedQuery? ReadElements(string query, MemcachedCommandShape shape)
    {
        MemcachedQuery? read = new(null, null);
        foreach (string element in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            read = read?.With(element, shape);
        }

        return read;
    }

    private MemcachedQuery? With(string element, MemcachedCommandShape shape)
    {
        string[] pair = element.Split('=', 2);
        string value = pair.Length == 2 ? Encoding.UTF8.GetString(UrlPercentDecoding.BytesOf(pair[1])) : string.Empty;
        return pair[0] switch
        {
            "exptime" => WithExpTime(value, shape.TakesExpTime && ExpTime is null),
            "flags" => WithFlags(value, shape.TakesFlags && Flags is null),
            _ => null,
        };
    }

    private MemcachedQuery? WithExpTime(string value, bool expected) =>
        expected && !value.StartsWith('+') && long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long expTime)
            ? this with { ExpTime = expTime }
            : null;

    private MemcachedQuery? WithFlags(string value, bool expected) =>
        expected && uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out uint flags)
            ? this with { Flags = flags }
            : null;
}
