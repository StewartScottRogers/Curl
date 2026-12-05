using System.Text;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// Turns text taken from the command line - a <c>--mail-from</c>, <c>--mail-rcpt</c> or
/// <c>--mail-auth</c> address - into the bytes the platform's curl sends, which are the bytes
/// curl received in its argv: UTF-8 on every platform (ADR-1542).
/// </summary>
/// <param name="encoding">The encoding the platform's curl receives its arguments in.</param>
internal sealed class SmtpCommandLineText(Encoding encoding)
{
    /// <summary>
    /// Gets the command-line text of every platform: UTF-8, as Windows' own Unicode curl 8.23.0 and curl on Linux and macOS
    /// receive and send it (ADR-1542, BL-6416).
    /// </summary>
    public static SmtpCommandLineText Platform { get; } = new(Encoding.UTF8);

    /// <summary>
    /// Gets <paramref name="text" /> as curl received it: its characters after a round trip
    /// through the argv encoding, so a best-fitted <c>ł</c> is <c>l</c>.
    /// </summary>
    /// <param name="text">The text as given on the command line.</param>
    /// <returns>The text curl sees.</returns>
    public string AsReceived(string text) => encoding.GetString(encoding.GetBytes(text));

    /// <summary>
    /// Gets <paramref name="text" /> as its argv bytes, one character per byte, ready for the
    /// Latin-1 control channel.
    /// </summary>
    /// <param name="text">The text to send.</param>
    /// <returns>One character per byte curl sends.</returns>
    public string ToWire(string text) => Encoding.Latin1.GetString(encoding.GetBytes(text));
}
