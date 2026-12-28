using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Description;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.ObliviousHttp.Relay;

namespace Curl.Extension.ObliviousHttp;

/// <summary>
/// The <c>--ohttp-relay</c> extension (ADR-1157): sends an HTTP transfer as an Oblivious HTTP request
/// (RFC 9458) through the named relay, encapsulated to the gateway key configuration <c>--ohttp-keys</c>
/// names. The relay needs that option: the target is never asked for its keys unbidden (ADR-1748).
/// The relay and the keys' server are each reached through the proxy their own URL selects (ADR-1702).
/// <c>Curl.Extension.Composition</c> registers its options, description and transfer hook.
/// </summary>
public static class ObliviousHttpExtension
{
    /// <summary>Gets the <c>--ohttp-relay &lt;url&gt;</c> option.</summary>
    public static ExtensionOption RelayOption { get; } = new(
        "ohttp-relay",
        ExtensionOptionArgument.Value,
        "Send the HTTP request as an Oblivious HTTP request (RFC 9458) through the relay at <url>, reached through the proxy that URL selects (needs --ohttp-keys)");

    /// <summary>Gets the <c>--ohttp-keys &lt;file|url&gt;</c> option.</summary>
    public static ExtensionOption KeysOption { get; } = new(
        "ohttp-keys",
        ExtensionOptionArgument.Value,
        "Read the gateway's application/ohttp-keys from <file>, or GET them from an http:// or https:// <url>, directly and not through the relay, so that server sees the client's address (needs --ohttp-relay)");

    /// <summary>Gets what <c>curl --extended-help</c> says about the extension.</summary>
    public static ExtensionDescription Description { get; } = new(
        "ohttp-relay",
        "Sends HTTP requests as Oblivious HTTP through a relay, encapsulated to a gateway's key configuration (RFC 9458, RFC 9540). --ohttp-relay needs --ohttp-keys, the file or URL of that configuration, and --ohttp-keys needs --ohttp-relay. Cookies are sent only as given by -b <name=value>, inside the encapsulated request; a cookie file or jar (-b <file>, -c) is refused, so that no cookie links one request to another; put the same -b string on two requests and you link them yourself. Redirects are not followed: -L is refused.",
        [],
        [RelayOption, KeysOption],
        new Uri("https://www.rfc-editor.org/rfc/rfc9458"));

    /// <summary>Gives the extension's transfer hook when the option group gave <c>--ohttp-relay</c>.</summary>
    /// <param name="values">The option group's extension options.</param>
    /// <returns>The hook for the named relay, or <see langword="null" /> when neither option was given.</returns>
    /// <exception cref="ArgumentException">One of <c>--ohttp-relay</c> and <c>--ohttp-keys</c> was given without the other.</exception>
    public static ITransferHook? HookFor(ExtensionOptionValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        string? keys = values.ValueOf(KeysOption);
        return (values.ValueOf(RelayOption), keys) switch
        {
            ({ } relay, { } source) => new ObliviousHttpTransferHook(relay, source),
            (null, null) => null,
            (_, null) => throw new ArgumentException("--ohttp-relay needs --ohttp-keys", nameof(values)),
            _ => throw new ArgumentException("--ohttp-keys needs --ohttp-relay", nameof(values)),
        };
    }
}
