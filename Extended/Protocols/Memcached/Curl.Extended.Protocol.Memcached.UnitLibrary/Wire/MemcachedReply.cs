using System.Globalization;
using System.Text;
using Curl.Extended.Protocol.Memcached.Url;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Memcached.Wire;

/// <summary>
/// Reads the whole reply to one command and gives what curl writes for it: a value exactly as stored, any other reply as
/// lines ended by LF. A reply that is not the command's success throws <see cref="MemcachedReplyException"/>, so
/// nothing is written for it.
/// </summary>
internal static class MemcachedReply
{
    /// <summary>The largest value read: memcached's largest item size, 1024 MiB (ADR-1999).</summary>
    internal const int MaximumValueLength = 1024 * 1024 * 1024;

    /// <summary>The most bytes of <c>stats</c> lines read (ADR-1999).</summary>
    internal const int MaximumStatisticsLength = 1024 * 1024;

    /// <summary>The line a server answers that wants a login first.</summary>
    internal const string Unauthenticated = "CLIENT_ERROR unauthenticated";

    /// <summary>Reads the reply to <paramref name="command"/> and gives the bytes to write out.</summary>
    internal static async ValueTask<byte[]> ReadAsync(MemcachedReplyReader reader, MemcachedUrlCommand command)
    {
        string line = await reader.ReadLineAsync().ConfigureAwait(false);
        return command.Shape.ReplyForm switch
        {
            MemcachedReplyForm.Value => await ValueAsync(reader, command, line).ConfigureAwait(false),
            MemcachedReplyForm.Statistics => await StatisticsAsync(reader, line).ConfigureAwait(false),
            _ => OneLine(command.Shape, line),
        };
    }

    private static byte[] OneLine(MemcachedCommandShape shape, string line) => shape.ReplyForm switch
    {
        MemcachedReplyForm.Version => Printed(line, line.StartsWith("VERSION ", StringComparison.Ordinal), line),
        MemcachedReplyForm.Number => Number(line),
        _ => Printed(line, line == shape.SuccessLine, line),
    };

    /// <summary>Gives the failure a reply line that is not the command's success stands for.</summary>
    internal static MemcachedReplyException FailureOf(string line)
    {
        CurlExitCode exitCode = line switch
        {
            "NOT_FOUND" => CurlExitCode.RemoteFileNotFound,
            "NOT_STORED" => CurlExitCode.UploadFailed,
            Unauthenticated => CurlExitCode.LoginDenied,
            _ => CurlExitCode.WeirdServerReply,
        };
        return new MemcachedReplyException(exitCode, $"memcached server answered: {line}");
    }

    private static byte[] Printed(string line, bool succeeded, string printed) =>
        succeeded ? Encoding.UTF8.GetBytes(printed + "\n") : throw FailureOf(line);

    /// <summary>A new number; spaces after it, which protocol.txt allows, are not written (ADR-1999).</summary>
    private static byte[] Number(string line)
    {
        string number = line.TrimEnd(' ');
        return Printed(line, ulong.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out _), number);
    }

    /// <summary>Reads <c>VALUE key flags length [cas]</c>, the value and <c>END</c>; <c>END</c> alone is a missing key.</summary>
    private static async ValueTask<byte[]> ValueAsync(MemcachedReplyReader reader, MemcachedUrlCommand command, string line)
    {
        if (line == "END")
        {
            throw new MemcachedReplyException(CurlExitCode.RemoteFileNotFound, "The memcached server has no such key");
        }

        byte[] value = await reader.ReadBlockAsync(ValueLengthOf(line, command.Key)).ConfigureAwait(false);
        return await reader.ReadLineAsync().ConfigureAwait(false) == "END"
            ? value
            : throw MemcachedReplyReader.Unreadable("no END after the value");
    }

    private static int ValueLengthOf(string line, byte[] key)
    {
        string[] words = line.Split(' ');
        if (words[0] != "VALUE")
        {
            throw FailureOf(line);
        }

        return NamesKey(words, key) ? LengthIn(words[3], line) : throw MemcachedReplyReader.Unreadable(line);
    }

    private static bool NamesKey(string[] words, byte[] key) => words.Length is 4 or 5 && words[1] == Encoding.UTF8.GetString(key);

    private static int LengthIn(string word, string line) =>
        int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out int length) && length <= MaximumValueLength
            ? length
            : throw MemcachedReplyReader.Unreadable(line);

    private static async ValueTask<byte[]> StatisticsAsync(MemcachedReplyReader reader, string line)
    {
        using MemoryStream statistics = new();
        for (; line != "END"; line = await reader.ReadLineAsync().ConfigureAwait(false))
        {
            statistics.Write(Printed(line, line.StartsWith("STAT ", StringComparison.Ordinal), line));
            if (statistics.Length > MaximumStatisticsLength)
            {
                throw MemcachedReplyReader.Unreadable("too many statistics");
            }
        }

        return statistics.ToArray();
    }
}
