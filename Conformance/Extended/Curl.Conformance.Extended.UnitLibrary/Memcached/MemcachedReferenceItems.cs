using System.Globalization;

namespace Curl.Conformance.Extended.Memcached;

/// <summary>
/// The items of a <see cref="MemcachedReferenceServer" />, shared by its connections: what memcached's protocol.txt says each
/// command does to them, and the reply lines memcached 1.6.39 was measured to send (BL-7452). Keys are the Latin-1 of their
/// bytes, so every byte is kept.
/// </summary>
/// <param name="time">The clock expiry times are counted on.</param>
internal sealed class MemcachedReferenceItems(TimeProvider time)
{
    /// <summary>The largest value memcached takes by default.</summary>
    internal const int LargestValue = 1024 * 1024;

    // protocol.txt: an exptime of up to 30 days is that many seconds from now; more is a Unix time.
    private const int LongestRelativeExpiry = 2592000;

    private const string Stored = "STORED\r\n";

    private const string NotStored = "NOT_STORED\r\n";

    private const string NotFound = "NOT_FOUND\r\n";

    private const string TooLarge = "SERVER_ERROR object too large for cache\r\n";

    private readonly Lock gate = new();

    private readonly Dictionary<string, Item> items = new(StringComparer.Ordinal);

    /// <summary>Gives the value block of <paramref name="key" /> and <c>END</c>, after setting its expiry when one is given.</summary>
    internal byte[] Get(string key, long? exptime)
    {
        lock (gate)
        {
            if (Find(key) is not { } item)
            {
                return "END\r\n"u8.ToArray();
            }

            if (exptime is { } seconds)
            {
                items[key] = item with { Expires = ExpiryOf(seconds) };
            }

            return [.. Latin1($"VALUE {key} {item.Flags} {item.Value.Length}\r\n"), .. item.Value, .. "\r\nEND\r\n"u8];
        }
    }

    /// <summary>Runs <c>set</c>, <c>add</c>, <c>replace</c>, <c>append</c> or <c>prepend</c> and gives its reply line.</summary>
    internal string Store(string command, string key, uint flags, long exptime, byte[] data)
    {
        lock (gate)
        {
            Item? old = Find(key);
            Item given = new(data, flags, ExpiryOf(exptime));
            if (command == "set")
            {
                return Put(key, given);
            }

            if (command == "add")
            {
                return old is null ? Put(key, given) : NotStored;
            }

            return old is null ? NotStored : Put(key, Combine(command, old, given));
        }
    }

    // replace takes the new item; append and prepend keep the old item's flags and expiry.
    private static Item Combine(string command, Item old, Item given) => command switch
    {
        "replace" => given,
        "append" => old with { Value = [.. old.Value, .. given.Value] },
        _ => old with { Value = [.. given.Value, .. old.Value] },
    };
    /// <summary>Refuses a value over <see cref="LargestValue" />; after <c>set</c> alone the older value goes too (measured).</summary>
    internal string RefuseTooLarge(string command, string key)
    {
        lock (gate)
        {
            if (command == "set")
            {
                items.Remove(key);
            }

            return TooLarge;
        }
    }

    /// <summary>Removes <paramref name="key" />.</summary>
    internal string Delete(string key)
    {
        lock (gate)
        {
            return Find(key) is not null && items.Remove(key) ? "DELETED\r\n" : NotFound;
        }
    }

    /// <summary>Sets when <paramref name="key" /> expires.</summary>
    internal string Touch(string key, long exptime)
    {
        lock (gate)
        {
            if (Find(key) is not { } item)
            {
                return NotFound;
            }

            items[key] = item with { Expires = ExpiryOf(exptime) };
            return "TOUCHED\r\n";
        }
    }

    /// <summary>
    /// Adds <paramref name="delta" /> to the number under <paramref name="key" />, or takes it away: <c>incr</c> wraps at 64
    /// bits, <c>decr</c> stops at 0, and a shorter number is padded with spaces to the old length (protocol.txt, measured).
    /// </summary>
    internal string Change(string key, ulong delta, bool increments)
    {
        lock (gate)
        {
            if (Find(key) is not { } item)
            {
                return NotFound;
            }

            if (!ulong.TryParse(System.Text.Encoding.Latin1.GetString(item.Value).Trim(' '), NumberStyles.None, CultureInfo.InvariantCulture, out ulong old))
            {
                return "CLIENT_ERROR cannot increment or decrement non-numeric value\r\n";
            }

            ulong changed = increments ? unchecked(old + delta) : old - Math.Min(old, delta);
            string number = changed.ToString(CultureInfo.InvariantCulture);
            items[key] = item with { Value = Latin1(number.PadRight(item.Value.Length)) };
            return number + "\r\n";
        }
    }

    /// <summary>Removes every item.</summary>
    internal string Flush()
    {
        lock (gate)
        {
            items.Clear();
            return "OK\r\n";
        }
    }

    /// <summary>Gives a few of memcached's <c>STAT</c> lines and <c>END</c>.</summary>
    internal string Stats()
    {
        lock (gate)
        {
            return $"STAT pid 1\r\nSTAT time {time.GetUtcNow().ToUnixTimeSeconds()}\r\nSTAT version 1.6.39\r\nSTAT curr_items {items.Count}\r\nEND\r\n";
        }
    }

    private static byte[] Latin1(string text) => System.Text.Encoding.Latin1.GetBytes(text);

    private Item? Find(string key)
    {
        if (items.TryGetValue(key, out Item? item) && item.Expires > time.GetUtcNow())
        {
            return item;
        }

        items.Remove(key);
        return null;
    }

    private string Put(string key, Item item)
    {
        if (item.Value.Length > LargestValue)
        {
            return TooLarge;
        }

        items[key] = item;
        return Stored;
    }

    // memcached keeps the low 32 bits of an exptime, signed (measured).
    private DateTimeOffset ExpiryOf(long exptime) => unchecked((int)exptime) switch
    {
        0 => DateTimeOffset.MaxValue,
        < 0 => DateTimeOffset.MinValue,
        <= LongestRelativeExpiry and var seconds => time.GetUtcNow().AddSeconds(seconds),
        var unixTime => DateTimeOffset.FromUnixTimeSeconds(unixTime),
    };

    private sealed record Item(byte[] Value, uint Flags, DateTimeOffset Expires);
}
