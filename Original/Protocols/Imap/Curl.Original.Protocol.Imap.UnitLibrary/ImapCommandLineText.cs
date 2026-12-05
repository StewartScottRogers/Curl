using System.Text;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// Turns text taken from the command line - the <c>-u</c> user and password <c>LOGIN</c>
/// carries, or the <c>-X</c> command - into the bytes the platform's curl sends, which are the
/// bytes curl received in its argv: UTF-8 on every platform (ADR-1542).
/// </summary>
/// <param name="encoding">The encoding the platform's curl receives its arguments in.</param>
internal sealed class ImapCommandLineText(Encoding encoding)
{
    /// <summary>
    /// Gets the command-line text of every platform: UTF-8, as Windows' own Unicode curl 8.23.0 and curl on Linux and macOS
    /// receive and send it (ADR-1542, BL-6416).
    /// </summary>
    public static ImapCommandLineText Platform { get; } = new(Encoding.UTF8);

    /// <summary>
    /// Gets <paramref name="text" /> as its argv bytes, one character per byte, ready for the
    /// Latin-1 control channel.
    /// </summary>
    /// <param name="text">The text as given on the command line.</param>
    /// <returns>One character per byte curl sends.</returns>
    public string ToWire(string text) => Encoding.Latin1.GetString(encoding.GetBytes(text));
}
