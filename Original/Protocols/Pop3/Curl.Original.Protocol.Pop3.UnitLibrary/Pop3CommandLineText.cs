using System.Text;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// Turns text taken from the command line - a <c>-X</c> custom request - into the bytes the platform's curl sends,
/// which are the bytes curl received in its argv: UTF-8 on every platform (ADR-1542, superseding ADR-0907).
/// </summary>
/// <param name="encoding">The encoding the platform's curl receives its arguments in.</param>
internal sealed class Pop3CommandLineText(Encoding encoding)
{
    /// <summary>
    /// Gets the command-line text of every platform: UTF-8, as Windows' own Unicode curl 8.23.0 and curl on Linux and macOS
    /// receive and send it (ADR-1542, BL-6416).
    /// </summary>
    public static Pop3CommandLineText Platform { get; } = new(Encoding.UTF8);

    /// <summary>
    /// Gets <paramref name="text" /> as the bytes curl received in its argv.
    /// </summary>
    /// <param name="text">The text as given on the command line.</param>
    /// <returns>The text's bytes in the argv encoding.</returns>
    public byte[] GetBytes(string text) => encoding.GetBytes(text);

    /// <summary>
    /// Gets <paramref name="text" /> as its argv bytes, one character per byte, ready for the Latin-1 control channel:
    /// the <c>-u</c> user name and password <c>USER</c>, <c>PASS</c> and <c>APOP</c> carry (BL-6416).
    /// </summary>
    /// <param name="text">The text as given on the command line.</param>
    /// <returns>One character per byte curl sends.</returns>
    public string ToWire(string text) => Encoding.Latin1.GetString(encoding.GetBytes(text));
}
