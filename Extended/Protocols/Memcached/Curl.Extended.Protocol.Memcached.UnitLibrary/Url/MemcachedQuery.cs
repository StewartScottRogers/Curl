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
    /// <param name="query">The URL's query without its <c>?</c>, or <see langword="null"/>.</param>
    /// <param name="shape">The command and what it takes.</param>
    /// <param name="refusal">What is wrong with the query, naming the query key; empty when it is read.</param>
    internal static MemcachedQuery? Read(string? query, MemcachedCommandShape shape, out string refusal)
    {
        (MemcachedQuery read, string wrongElement) = ReadElements(query ?? string.Empty, shape);
        refusal = wrongElement.Length == 0 ? MissingKeyRefusalOf(read, shape) : wrongElement;
        return refusal.Length == 0 ? read : null;
    }

    private static (MemcachedQuery Read, string Refusal) ReadElements(string query, MemcachedCommandShape shape)
    {
        (MemcachedQuery Read, string Refusal) result = (new(null, null), string.Empty);
        foreach (string element in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            if (result.Refusal.Length == 0)
            {
                result = result.Read.With(element, shape);
            }
        }

        return result;
    }

    private static string MissingKeyRefusalOf(MemcachedQuery read, MemcachedCommandShape shape) =>
        shape.NeedsExpTime && read.ExpTime is null ? $"The memcached command {shape.Name} needs the query key exptime" : string.Empty;

    private static bool Takes(MemcachedCommandShape shape, string key) =>
        (key == "exptime" && shape.TakesExpTime) || (key == "flags" && shape.TakesFlags);

    private (MemcachedQuery Read, string Refusal) With(string element, MemcachedCommandShape shape)
    {
        string[] pair = element.Split('=', 2);
        string key = pair[0];
        if (!Takes(shape, key))
        {
            return (this, $"The memcached command {shape.Name} takes no query key '{key}'");
        }

        string value = pair.Length == 2 ? Encoding.UTF8.GetString(UrlPercentDecoding.BytesOf(pair[1])) : string.Empty;
        return key == "exptime" ? WithExpTime(value) : WithFlags(value);
    }

    private (MemcachedQuery Read, string Refusal) WithExpTime(string value)
    {
        if (ExpTime is not null)
        {
            return GivenTwice("exptime");
        }

        return !value.StartsWith('+') && int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int expTime)
            ? (this with { ExpTime = expTime }, string.Empty)
            : OutOfRange("exptime", int.MinValue, int.MaxValue);
    }

    private (MemcachedQuery Read, string Refusal) WithFlags(string value)
    {
        if (Flags is not null)
        {
            return GivenTwice("flags");
        }

        return uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out uint flags)
            ? (this with { Flags = flags }, string.Empty)
            : OutOfRange("flags", uint.MinValue, uint.MaxValue);
    }

    private (MemcachedQuery Read, string Refusal) GivenTwice(string key) =>
        (this, $"The memcached query key {key} is given twice");

    private (MemcachedQuery Read, string Refusal) OutOfRange(string key, long minimum, long maximum) =>
        (this, $"The value of the memcached query key {key} is not a whole number from {minimum} to {maximum}");
}
