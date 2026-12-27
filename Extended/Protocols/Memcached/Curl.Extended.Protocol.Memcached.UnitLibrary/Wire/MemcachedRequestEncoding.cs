using System.Globalization;
using System.Text;
using Curl.Extended.Protocol.Memcached.Url;

namespace Curl.Extended.Protocol.Memcached.Wire;

/// <summary>Writes a command as the bytes of memcached's text protocol (protocol.txt).</summary>
internal static class MemcachedRequestEncoding
{
    private static ReadOnlySpan<byte> LineEnd => "\r\n"u8;

    /// <summary>
    /// Gives the request of <paramref name="command"/>: its line, and for a storage command the line's
    /// <c>flags exptime length</c> and the data block of <paramref name="data"/>.
    /// </summary>
    /// <param name="command">The command the URL names.</param>
    /// <param name="data">What a storage command stores; not read for any other.</param>
    internal static byte[] Encode(MemcachedUrlCommand command, ReadOnlyMemory<byte> data)
    {
        using MemoryStream request = new();
        WriteText(request, command.Shape.Name);
        if (command.Shape.Kind == MemcachedCommandKind.Gat)
        {
            WriteText(request, Invariant($" {command.ExpTime}"));
        }

        WriteKey(request, command.Key);
        WriteText(request, ArgumentsAfterKey(command, data.Length));
        request.Write(LineEnd);
        if (command.Shape.TakesData)
        {
            request.Write(data.Span);
            request.Write(LineEnd);
        }

        return request.ToArray();
    }

    private static string ArgumentsAfterKey(MemcachedUrlCommand command, int dataLength) => command.Shape switch
    {
        { TakesData: true } => Invariant($" {command.Flags} {command.ExpTime} {dataLength}"),
        { Kind: MemcachedCommandKind.Incr or MemcachedCommandKind.Decr } => Invariant($" {command.Amount}"),
        { Kind: MemcachedCommandKind.Touch } => Invariant($" {command.ExpTime}"),
        _ => string.Empty,
    };

    private static void WriteKey(MemoryStream request, byte[] key)
    {
        if (key.Length > 0)
        {
            request.WriteByte((byte)' ');
            request.Write(key);
        }
    }

    private static void WriteText(MemoryStream request, string text) => request.Write(Encoding.ASCII.GetBytes(text));

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
