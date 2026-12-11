using System.Globalization;
using System.Net;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.OAuth2.Flows;
using Curl.Extension.OAuth2.Http;
using Curl.Extension.OAuth2.Wire;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.OAuth2.Options;

/// <summary>What the OAuth2 options of one option group ask for (ADR-1075).</summary>
/// <param name="Flow">The grant.</param>
/// <param name="Request">The token endpoint, client and scope.</param>
/// <param name="FlowEndpoint">The device authorization or authorization endpoint; <see langword="null"/> for client credentials.</param>
/// <param name="RedirectPort">The loopback port for the PKCE redirect, 0 for any free one.</param>
/// <param name="CacheDirectory">The token cache directory, or <see langword="null"/> for no cache.</param>
internal sealed record OAuth2Configuration(OAuth2FlowKind Flow, OAuth2FlowRequest Request, Uri? FlowEndpoint, int RedirectPort, string? CacheDirectory)
{
    /// <summary>Reads the options.</summary>
    /// <param name="values">The option group's extension option values.</param>
    /// <param name="defaultCacheDirectory">The cache directory when <c>--oauth2-token-cache</c> is not given.</param>
    /// <returns>The configuration, or <see langword="null"/> when no flow option was given.</returns>
    /// <exception cref="OAuth2OptionException">An option is missing or wrong.</exception>
    public static OAuth2Configuration? Read(ExtensionOptionValues values, string? defaultCacheDirectory)
    {
        var given = OAuth2Options.Flows.Where(flow => values.IsGiven(flow.Option)).ToList();
        if (given.Count == 0)
        {
            return null;
        }

        if (given.Count > 1)
        {
            throw new OAuth2OptionException("Use only one of --oauth2-client-credentials, --oauth2-device and --oauth2-pkce.");
        }

        var (kind, option) = given[0];
        var clientId = values.ValueOf(OAuth2Options.ClientId) ?? throw new OAuth2OptionException($"--{option.Name} needs --oauth2-client-id.");
        var clientSecret = values.ValueOf(OAuth2Options.ClientSecret);
        var tokenEndpoint = ReadUrl(values, option, option);
        RefuseSecretOverPlainHttp(clientSecret, option, tokenEndpoint, values.ConnectionOverrides);
        OAuth2FlowRequest request = new(
            tokenEndpoint,
            new OAuth2Client(clientId, clientSecret, OAuth2ClientAuthentication.Basic),
            values.ValueOf(OAuth2Options.Scope))
        {
            Grant = GrantOf(kind),
        };
        var flowEndpoint = ReadFlowEndpoint(values, kind, option);
        if (kind == OAuth2FlowKind.Device)
        {
            RefuseSecretOverPlainHttp(clientSecret, OAuth2Options.DeviceUrl, flowEndpoint!, values.ConnectionOverrides);
        }

        return new(kind, request, flowEndpoint, ReadRedirectPort(values), ReadCacheDirectory(values, defaultCacheDirectory));
    }

    /// <summary>Makes the flow the options ask for.</summary>
    /// <param name="httpClient">Sends the flow's requests.</param>
    /// <param name="services">Curl's connector and listener.</param>
    /// <param name="timeProvider">Paces the device flow's polling.</param>
    /// <param name="messages">Where the instructions for the user go.</param>
    /// <param name="randomBytes">Gives cryptographically random octets.</param>
    /// <returns>The flow.</returns>
    public IOAuth2TokenFlow FlowFor(
        OAuth2HttpClient httpClient, TransferHookServices services, TimeProvider timeProvider, TextWriter messages, Func<int, byte[]> randomBytes) => Flow switch
        {
            OAuth2FlowKind.Device => new OAuth2DeviceAuthorizationFlow(httpClient, timeProvider, messages, Request, FlowEndpoint!),
            OAuth2FlowKind.AuthorizationCodeWithPkce => new OAuth2AuthorizationCodeFlow(
                httpClient, services.Listener, messages, randomBytes, Request, FlowEndpoint!.OriginalString, RedirectPort),
            _ => new OAuth2ClientCredentialsFlow(httpClient, Request),
        };

    private static string GrantOf(OAuth2FlowKind kind) => kind switch
    {
        OAuth2FlowKind.Device => "urn:ietf:params:oauth:grant-type:device_code",
        OAuth2FlowKind.AuthorizationCodeWithPkce => "authorization_code",
        _ => "client_credentials",
    };

    private static Uri? ReadFlowEndpoint(ExtensionOptionValues values, OAuth2FlowKind kind, ExtensionOption flowOption) => kind switch
    {
        OAuth2FlowKind.Device => ReadUrl(values, OAuth2Options.DeviceUrl, flowOption),
        OAuth2FlowKind.AuthorizationCodeWithPkce => ReadUrl(values, OAuth2Options.AuthorizeUrl, flowOption),
        _ => null,
    };

    private static Uri ReadUrl(ExtensionOptionValues values, ExtensionOption option, ExtensionOption flowOption)
    {
        var text = values.ValueOf(option) ?? throw new OAuth2OptionException($"--{flowOption.Name} needs --{option.Name}.");
        return Uri.TryCreate(text, UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp)
            ? url
            : throw new OAuth2OptionException($"--{option.Name} needs an http or https URL, not \"{text}\".");
    }

    /// <summary>
    /// Refuses an endpoint the client secret would reach in cleartext (EXT-177, ADR-1563): RFC 6749 §2.3.1 and §3.2 require
    /// TLS wherever the client password is sent, so with <c>--oauth2-client-secret</c> an <c>http</c> endpoint is accepted only
    /// at a loopback IP literal, which never leaves the machine - and only when no <c>--connect-to</c> mapping or
    /// <c>--resolve</c> entry sends that connection to an address that is not loopback (EXT-201, ADR-1613).
    /// </summary>
    private static void RefuseSecretOverPlainHttp(string? clientSecret, ExtensionOption option, Uri endpoint, ExtensionConnectionOverrides overrides)
    {
        if (clientSecret is not null && endpoint.Scheme == Uri.UriSchemeHttp && !StaysOnLoopback(endpoint, overrides))
        {
            throw new OAuth2OptionException(PlainHttpSecretMessage(option, endpoint));
        }
    }

    /// <summary>
    /// Gives why the flow must not run through the transfer's <paramref name="proxy" />, or <see langword="null" /> when it
    /// may: with a client secret, a plain-<c>http</c> token or device endpoint the <paramref name="noProxy" /> list does not
    /// exempt would reach a proxy whose host is not a loopback address in cleartext, so the secret would leave the machine
    /// (ADR-1621). An <c>https</c> endpoint is tunnelled through any proxy and stays allowed.
    /// </summary>
    /// <param name="proxy">The transfer's proxy, or <see langword="null" /> for none.</param>
    /// <param name="noProxy">The transfer's no-proxy list, or <see langword="null" />.</param>
    /// <returns>The <c>needs an https URL</c> message naming the endpoint's option, or <see langword="null" />.</returns>
    internal string? ProxiedPlainHttpSecretRefusal(ProxyEndpoint? proxy, string? noProxy) =>
        Request.Client.ClientSecret is null || proxy is null || IsLoopbackAddress(proxy.Host) ? null : CleartextEndpointRefusal(noProxy);

    /// <summary>Gives the refusal for the first endpoint, token then device, that would be sent through the proxy in cleartext, or <see langword="null" />.</summary>
    private string? CleartextEndpointRefusal(string? noProxy)
    {
        if (SendsInCleartextThroughProxy(Request.TokenEndpoint, noProxy))
        {
            return PlainHttpSecretMessage(FlowOption, Request.TokenEndpoint);
        }

        return Flow == OAuth2FlowKind.Device && SendsInCleartextThroughProxy(FlowEndpoint!, noProxy)
            ? PlainHttpSecretMessage(OAuth2Options.DeviceUrl, FlowEndpoint!)
            : null;
    }

    /// <summary>Gets the option that chose the flow, which names the token endpoint.</summary>
    private ExtensionOption FlowOption => OAuth2Options.Flows.First(flow => flow.Kind == Flow).Option;

    private static bool SendsInCleartextThroughProxy(Uri endpoint, string? noProxy) =>
        endpoint.Scheme == Uri.UriSchemeHttp && !NoProxyList.Exempts(endpoint.IdnHost, noProxy);

    private static bool IsLoopbackAddress(string host) =>
        IPAddress.TryParse(host.Trim('[', ']'), out var address) && IPAddress.IsLoopback(address);

    private static string PlainHttpSecretMessage(ExtensionOption option, Uri endpoint) =>
        $"--{option.Name} needs an https URL when a client secret is sent, not \"{endpoint.OriginalString}\".";

    private static bool StaysOnLoopback(Uri endpoint, ExtensionConnectionOverrides overrides)
    {
        if (!IsLoopbackAddressLiteral(endpoint))
        {
            return false;
        }

        var destination = new ConnectToMappings(overrides.ConnectToMappings).Map(endpoint.Host, endpoint.Port);
        return ResolveOverrides.Parse(overrides.ResolveEntries).Find(destination.Host, destination.Port) is { } pinned
            ? pinned.All(IPAddress.IsLoopback)
            : IPAddress.TryParse(destination.Host.Trim('[', ']'), out var address) && IPAddress.IsLoopback(address);
    }

    private static bool IsLoopbackAddressLiteral(Uri endpoint) =>
        endpoint.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6 && endpoint.IsLoopback;

    private static int ReadRedirectPort(ExtensionOptionValues values)
    {
        var text = values.ValueOf(OAuth2Options.RedirectPort);
        if (text is null)
        {
            return 0;
        }

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port <= ushort.MaxValue
            ? port
            : throw new OAuth2OptionException($"--oauth2-redirect-port needs a port from 0 to 65535, not \"{text}\".");
    }

    private static string? ReadCacheDirectory(ExtensionOptionValues values, string? defaultCacheDirectory) =>
        values.ValueOf(OAuth2Options.TokenCache) is { } directory
            ? (directory.Length == 0 ? null : directory)
            : defaultCacheDirectory;
}
