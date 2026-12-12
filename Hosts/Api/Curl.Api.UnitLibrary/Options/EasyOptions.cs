using Curl.Api.Callbacks;
using Curl.Api.Options.Authentication;
using Curl.Api.Options.Behaviour;
using Curl.Api.Options.Http;
using Curl.Api.Options.Network;
using Curl.Api.Options.Protocols;
using Curl.Api.Options.Proxy;
using Curl.Api.Options.Tls;

namespace Curl.Api.Options;

/// <summary>
/// Every <c>curl_easy_setopt</c> option of one easy handle (ADR-0506, "The engine's input is a
/// CLI-neutral option model"): one property per option group, each defaulting to that group's
/// default record, so a new instance is a fresh handle's options and <c>curl_easy_reset</c> is
/// "back to <c>new EasyOptions()</c>".
/// </summary>
public sealed record EasyOptions
{
    /// <summary>The behaviour options (verbosity, progress, signals and the like). Default: every one at libcurl's default.</summary>
    public EasyBehaviourOptions Behaviour { get; init; } = new();

    /// <summary>The transfer options (range, resume, upload, speed limits, timeout). Default: every one at libcurl's default.</summary>
    public EasyTransferOptions Transfer { get; init; } = new();

    /// <summary>The connection, name resolution and connection-reuse options. Default: every one at libcurl's default.</summary>
    public EasyNetworkOptions Network { get; init; } = new();

    /// <summary>The TLS options. Default: every one at libcurl's default.</summary>
    public EasyTlsOptions Tls { get; init; } = new();

    /// <summary>The authentication options. Default: every one at libcurl's default.</summary>
    public EasyAuthenticationOptions Authentication { get; init; } = new();

    /// <summary>The proxy options. Default: every one at libcurl's default.</summary>
    public EasyProxyOptions Proxy { get; init; } = new();

    /// <summary>The HTTP options. Default: every one at libcurl's default.</summary>
    public EasyHttpOptions Http { get; init; } = new();

    /// <summary>The protocol-specific options (FTP, SSH, SMTP, TFTP, TELNET, RTSP, WebSocket). Default: every one at libcurl's default.</summary>
    public EasyProtocolOptions Protocols { get; init; } = new();

    /// <summary>The <c>CURLOPT_*FUNCTION</c> callbacks. Default: every one unset.</summary>
    public EasyCallbackOptions Callbacks { get; init; } = new();

    /// <summary>
    /// The options of Curl's extensions this transfer sets (BL-5617, ADR-1319), by long option name without <c>--</c>; a flag's value is empty.
    /// A host that activates extensions reads them; one that does not ignores them. Default none.
    /// </summary>
    public IReadOnlyDictionary<string, string> ExtensionOptions { get; init; } = System.Collections.Frozen.FrozenDictionary<string, string>.Empty;

    /// <summary>
    /// The standard input the extensions' hooks read for this transfer (ADR-1636), or <see langword="null"/> for an empty stream.
    /// A host that does not activate extensions ignores it. Default <see langword="null"/>.
    /// </summary>
    public Stream? ExtensionStandardInput { get; init; }

    /// <summary>
    /// Where the extensions' hooks write what they tell the user for this transfer (ADR-1636), or <see langword="null"/> to
    /// discard it. A host that does not activate extensions ignores it. Default <see langword="null"/>.
    /// </summary>
    public TextWriter? ExtensionStandardError { get; init; }
}
