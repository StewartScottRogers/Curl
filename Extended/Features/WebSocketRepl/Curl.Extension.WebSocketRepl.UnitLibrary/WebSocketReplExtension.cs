using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Description;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.WebSocketRepl.Session;
using Curl.Extension.WebSocketRepl.Transfer;
using System.Runtime.CompilerServices;
using System.Text;
using Curl.WebSocket;

namespace Curl.Extension.WebSocketRepl;

/// <summary>
/// The <c>--ws-repl</c> extension (ADR-1081): on a <c>ws://</c> or <c>wss://</c> URL, opens the connection itself,
/// performs RFC 6455's opening handshake and holds an interactive session, typed lines from the transfer's standard input sent as
/// messages and received messages written to the transfer's output. <c>Curl.Extension.Composition</c> registers its
/// option, description and transfer hook.
/// </summary>
public static class WebSocketReplExtension
{
    // One standard input has one pending line, so every hook reading the same stream shares its reader, across --next groups too.
    private static readonly ConditionalWeakTable<Stream, WebSocketReplLineReader> LineReaders = new();

    /// <summary>Gives the typed lines of <paramref name="standardInput" />, the one reader every session reading that stream shares (ADR-1633).</summary>
    /// <param name="standardInput">The transfer's standard input (<see cref="TransferHookServices.StandardInput" />).</param>
    /// <returns>The reader over <paramref name="standardInput" /> as UTF-8.</returns>
    public static WebSocketReplLineReader LinesOver(Stream standardInput)
    {
        ArgumentNullException.ThrowIfNull(standardInput);
        return LineReaders.GetValue(standardInput, stream => new WebSocketReplLineReader(Utf8ReaderOver(stream)));
    }

    /// <summary>
    /// Reads <paramref name="input" /> as UTF-8 whatever the console code page is, because a text frame carries UTF-8 (RFC 6455 section 5.6)
    /// and <c>Console.In</c> would decode redirected input in <c>Console.InputEncoding</c>.
    /// </summary>
    /// <param name="input">The raw standard input bytes.</param>
    /// <returns>A reader that decodes the bytes as UTF-8, with no byte order mark expected.</returns>
    public static TextReader Utf8ReaderOver(Stream input)
    {
        ArgumentNullException.ThrowIfNull(input);
        return new StreamReader(input, new UTF8Encoding(false), false);
    }

    /// <summary>Gets the <c>--ws-repl</c> flag.</summary>
    public static ExtensionOption Option { get; } = new(
        "ws-repl",
        ExtensionOptionArgument.None,
        "Hold an interactive WebSocket session on a ws:// or wss:// URL: send typed lines, show replies, /binary, /ping, /close");

    /// <summary>Gets what <c>curl --extended-help</c> says about the extension.</summary>
    public static ExtensionDescription Description { get; } = new(
        "ws-repl",
        "Holds an interactive WebSocket session: sends each typed line as text, binary or a ping, shows each reply, and answers pings and closes. Cannot be combined with --ws-subprotocol or --ws-extended-connect (exit 2).",
        [],
        [Option],
        new Uri("https://www.rfc-editor.org/rfc/rfc6455"));

    /// <summary>Gives the extension's transfer hook when the option group gave <c>--ws-repl</c>.</summary>
    /// <param name="values">The option group's extension options.</param>
    /// <returns>The hook, reading lines from the transfer's standard input, or <see langword="null" /> when <c>--ws-repl</c> was not given.</returns>
    public static ITransferHook? HookFor(ExtensionOptionValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return values.IsGiven(Option) ? new WebSocketReplTransferHook(LinesOver, new SystemWebSocketRandomSource()) : null;
    }
}
