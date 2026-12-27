using System.Globalization;
using System.Text;
using Curl.Conformance.Extended.Harness;

namespace Curl.Conformance.Extended.Memcached;

/// <summary>
/// A memcached server written from the text protocol of memcached's protocol.txt and from what memcached 1.6.39 was measured
/// to answer (BL-7452 Notes): the commands curl's <c>memcached://</c> sends, on items every connection shares. The harness
/// records the bytes each side sends, and serves it over TCP or TLS by the route.
/// </summary>
/// <param name="account">
/// The user name, a space and the password a client must log in with, as memcached's <c>-Y</c> file has them, or
/// <see langword="null" /> for a server that needs no login.
/// </param>
/// <param name="time">The clock expiry times are counted on; the system's when <see langword="null" />.</param>
public sealed class MemcachedReferenceServer(string? account = null, TimeProvider? time = null) : IReferenceServer
{
    private const int LongestKey = 250;

    private const string Error = "ERROR\r\n";

    private const string BadLine = "CLIENT_ERROR bad command line format\r\n";

    private const string Unauthenticated = "CLIENT_ERROR unauthenticated\r\n";

    private const string BadExptime = "CLIENT_ERROR invalid exptime argument\r\n";

    private static readonly string[] StorageCommands = ["set", "add", "replace", "append", "prepend"];

    // Each command without data, with the fewest and the most words its line has; any other line is ERROR (measured).
    private static readonly Dictionary<string, (int Least, int Most, Func<MemcachedReferenceServer, string[], byte[]> Answer)> Commands = new(StringComparer.Ordinal)
    {
        ["get"] = (2, 2, static (server, words) => server.Retrieve(words[1], null)),
        ["gat"] = (2, 3, static (server, words) => server.GetAndTouch(words)),
        ["delete"] = (2, 3, static (server, words) => Latin1(server.items.Delete(words[1]))),
        ["incr"] = (3, 3, static (server, words) => Latin1(server.Change(words[1], words[2], true))),
        ["decr"] = (3, 3, static (server, words) => Latin1(server.Change(words[1], words[2], false))),
        ["touch"] = (3, 3, static (server, words) => server.Touch(words)),
        ["flush_all"] = (1, 2, static (server, words) => Latin1(server.items.Flush())),
        ["version"] = (1, int.MaxValue, static (server, words) => Latin1("VERSION 1.6.39\r\n")),
        ["stats"] = (1, 1, static (server, words) => Latin1(server.items.Stats())),
    };

    private readonly MemcachedReferenceItems items = new(time ?? TimeProvider.System);

    /// <inheritdoc />
    public async Task ServeAsync(ReferenceConnection connection, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connection);
        MemcachedReferenceRequestReader reader = new(connection);
        bool loggedIn = account is null;
        while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            string[] words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            byte[]? reply;
            if (loggedIn)
            {
                reply = words is ["quit", ..] ? null : await AnswerAsync(words, reader, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                (reply, loggedIn) = await AnswerBeforeLoginAsync(words, reader, cancellationToken).ConfigureAwait(false);
            }

            if (reply is null)
            {
                return;
            }

            await connection.WriteAsync(reply, cancellationToken).ConfigureAwait(false);
        }
    }

    private static byte[] Latin1(string text) => Encoding.Latin1.GetBytes(text);

    private static bool IsLogin(string[] words, out int length)
    {
        length = 0;
        return words.Length >= 5 && words[0] == "set" && int.TryParse(words[4], NumberStyles.None, CultureInfo.InvariantCulture, out length);
    }

    /// <summary>
    /// Before the login a <c>set</c> of any key is the login, its data the user name and the password; every other line is
    /// refused. memcached sends only the last reply to the lines that arrived together, so a refusal another line has
    /// overtaken is not sent (measured).
    /// </summary>
    private async ValueTask<(byte[]? Reply, bool LoggedIn)> AnswerBeforeLoginAsync(string[] words, MemcachedReferenceRequestReader reader, CancellationToken cancellationToken)
    {
        if (!IsLogin(words, out int length))
        {
            return (Refusal(reader, Unauthenticated), false);
        }

        (bool whole, byte[]? data) = await reader.ReadDataAsync(length, cancellationToken).ConfigureAwait(false);
        if (!whole)
        {
            return (null, false);
        }

        string? refusal = data is null ? "CLIENT_ERROR bad command line termination\r\n" : RefusalOfLogin(Encoding.Latin1.GetString(data));
        return refusal is null ? (Latin1("STORED\r\n"), true) : (Refusal(reader, refusal), false);
    }

    private static byte[] Refusal(MemcachedReferenceRequestReader reader, string reply) => reader.HoldsAnotherLine ? [] : Latin1(reply);

    // memcached looks at the first two words alone (measured).
    private string? RefusalOfLogin(string data)
    {
        string[] offered = data.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (offered.Length < 2)
        {
            return "CLIENT_ERROR bad authentication token format\r\n";
        }

        return $"{offered[0]} {offered[1]}" == account ? null : "CLIENT_ERROR authentication failure\r\n";
    }
    // The reply to one command, or null when the client closed inside its data.
    private async ValueTask<byte[]?> AnswerAsync(string[] words, MemcachedReferenceRequestReader reader, CancellationToken cancellationToken)
    {
        string name = words.FirstOrDefault(string.Empty);
        if (words.Length >= 5 && StorageCommands.Contains(name))
        {
            return await StoreAsync(words, reader, cancellationToken).ConfigureAwait(false);
        }

        return Commands.TryGetValue(name, out (int Least, int Most, Func<MemcachedReferenceServer, string[], byte[]> Answer) command)
            && words.Length >= command.Least && words.Length <= command.Most
                ? command.Answer(this, words)
                : Latin1(Error);
    }

    private byte[] GetAndTouch(string[] words)
    {
        if (words.Length == 2)
        {
            return Latin1("END\r\n");
        }

        return TryExptime(words[1], out long exptime) ? Retrieve(words[2], exptime) : Latin1(BadExptime);
    }

    private byte[] Touch(string[] words) =>
        Latin1(TryExptime(words[2], out long exptime) ? items.Touch(words[1], exptime) : BadExptime);
    private static bool TryExptime(string text, out long exptime) =>
        long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exptime);

    private byte[] Retrieve(string key, long? exptime) => key.Length > LongestKey ? Latin1(BadLine) : items.Get(key, exptime);

    private string Change(string key, string delta, bool increments) =>
        ulong.TryParse(delta, NumberStyles.None, CultureInfo.InvariantCulture, out ulong by)
            ? items.Change(key, by, increments)
            : "CLIENT_ERROR invalid numeric delta argument\r\n";

    // A line memcached refuses leaves its data unread, to be read as lines of their own (measured).
    private async ValueTask<byte[]?> StoreAsync(string[] words, MemcachedReferenceRequestReader reader, CancellationToken cancellationToken)
    {
        (string command, string key) = (words[0], words[1]);
        bool numbers = ulong.TryParse(words[2], NumberStyles.None, CultureInfo.InvariantCulture, out ulong flags)
            & TryExptime(words[3], out long exptime)
            & int.TryParse(words[4], NumberStyles.None, CultureInfo.InvariantCulture, out int length);
        if (!numbers || key.Length > LongestKey)
        {
            return Latin1(BadLine);
        }

        (bool whole, byte[]? data) = await reader.ReadDataAsync(length, cancellationToken).ConfigureAwait(false);
        if (!whole)
        {
            return null;
        }

        if (data is null)
        {
            return Latin1("CLIENT_ERROR bad data chunk\r\n");
        }

        // memcached keeps the low 32 bits of the flags (measured).
        return Latin1(length > MemcachedReferenceItems.LargestValue
            ? items.RefuseTooLarge(command, key)
            : items.Store(command, key, unchecked((uint)flags), exptime, data));
    }
}
